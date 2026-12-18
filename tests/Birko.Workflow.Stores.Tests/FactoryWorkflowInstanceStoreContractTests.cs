using Birko.Data.CosmosDB.Stores;
using Birko.Data.ElasticSearch.Stores;
using Birko.Data.InMemory.Stores;
using Birko.Data.JSON.Stores;
using Birko.Data.MongoDB.Stores;
using Birko.Data.RavenDB.Stores;
using Birko.Data.SQL.MSSql.Stores;
using Birko.Data.SQL.MySQL.Stores;
using Birko.Data.SQL.PostgreSQL.Stores;
using Birko.Data.SQL.SqLite.Stores;
using Birko.Data.Stores;
using Birko.Data.XML.Stores;
using Birko.Tests.Shared;
using Birko.Tests.Shared.Workflow;
using Birko.Workflow.Core;
using Birko.Workflow.Stores;
using Birko.Workflow.Stores.Models;
using Microsoft.Data.Sqlite;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Workflow.Stores.Tests;

/// <summary>
/// TASK-1032 — TASK-446's <see cref="WorkflowInstanceStoreContract"/> bound to <see cref="FactoryWorkflowInstanceStore{TData}"/>
/// over each backend's <see cref="IStoreFactory"/>. Each test starts from an empty store (destroyed and re-created) and
/// reads its raw row back through the factory's own store for the model.
/// </summary>
public abstract class FactoryWorkflowInstanceStoreContractTests : WorkflowInstanceStoreContract
{
    protected static readonly Action<StoreProviders> All = p => p
        .AddInMemory().AddJson().AddXml().AddSqLite().AddPostgreSQL().AddMySQL().AddMSSql()
        .AddMongoDB().AddElasticSearch().AddRavenDB().AddCosmosDB();

    protected FactoryWorkflowInstanceStoreContractTests(ITestOutputHelper output) : base(output) { }

    protected abstract IStoreFactory Factory();

    private IAsyncBulkStore<WorkflowInstanceModel> Raw() => Factory().GetAsyncStore<WorkflowInstanceModel>();

    public override async Task InitializeAsync()
    {
        if (!Ready()) return;
        await Raw().DestroyAsync();
        await Raw().InitAsync();
    }

    public override async Task DisposeAsync()
    {
        if (!Ready()) return;
        await Raw().DestroyAsync();
    }

    protected override IWorkflowInstanceStore<T> StoreFor<T>() => new FactoryWorkflowInstanceStore<T>(Factory());

    /// <summary>
    /// TASK-1093's merge gate: a row written before the version existed (null: a SQL column added later; on MongoDB the
    /// field may be missing, which the server's <c>Version: null</c> matches too) loads at version 0 and saves — it is not
    /// stuck behind a conditional write that never matches it.
    /// </summary>
    [Fact]
    public async Task A_row_with_no_version_loads_at_zero_and_saves()
    {
        if (!Ready()) return;
        var id = Guid.NewGuid();
        var legacy = WorkflowInstanceModel.FromInstance("OrderApproval",
            Birko.Workflow.Execution.WorkflowInstance<OrderData>.Restore(id, "Submitted", WorkflowStatus.Active, new OrderData { OrderId = "OLD" }));
        legacy.Version = null;
        await Raw().CreateAsync(legacy);
        // Written past the instance store, so made searchable here as the store does after its own writes.
        if (Raw() is IAsyncRefreshableStore refreshable) await refreshable.RefreshAsync();
        var store = StoreFor<OrderData>();

        var loaded = (await store.LoadAsync(id))!;
        loaded.Version.Should().Be(0);
        loaded.Data.Amount = 5m;
        await store.SaveAsync("OrderApproval", loaded);
        await SettleAsync();

        loaded.Version.Should().Be(1);
        (await Raw().ReadFirstAsync(x => x.Guid == id))!.Version.Should().Be(1);
        (await store.LoadAsync(id))!.Data.Amount.Should().Be(5m);
    }

    protected override async Task<RawRow?> RawRowAsync(Guid id)
    {
        var m = await Raw().ReadFirstAsync(x => x.Guid == id);
        return m == null ? null : new RawRow(m.WorkflowName, m.CurrentState, m.Status, m.DataJson);
    }
}

// ---- offline ---------------------------------------------------------------------------------------------------------

public sealed class InMemoryFactoryWorkflowInstanceStoreTests(ITestOutputHelper output) : FactoryWorkflowInstanceStoreContractTests(output)
{
    private readonly IStoreFactory _factory = StoreFactory.Create("InMemory", null, All);
    protected override bool Ready() => true;
    protected override IStoreFactory Factory() => _factory;
}

/// <summary>A file-backed backend: a folder (or database file) of its own per test.</summary>
public abstract class FileFactoryWorkflowInstanceStoreTests : FactoryWorkflowInstanceStoreContractTests, IDisposable
{
    private readonly string _dir;
    private readonly IStoreFactory _factory;

    protected FileFactoryWorkflowInstanceStoreTests(ITestOutputHelper output, string backend, Func<string, string> location) : base(output)
    {
        _dir = TestTempDirectory.Create("task1032-wf-" + backend.ToLowerInvariant());
        _factory = StoreFactory.Create(backend, location(_dir), All);
    }

    protected override bool Ready() => true;
    protected override IStoreFactory Factory() => _factory;

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        TestTempDirectory.Delete(_dir);
    }
}

public sealed class SqLiteFactoryWorkflowInstanceStoreTests(ITestOutputHelper output)
    : FileFactoryWorkflowInstanceStoreTests(output, "SqLite", dir => Path.Combine(dir, "workflow.db"));

public sealed class JsonFactoryWorkflowInstanceStoreTests(ITestOutputHelper output)
    : FileFactoryWorkflowInstanceStoreTests(output, "Json", dir => dir);

public sealed class XmlFactoryWorkflowInstanceStoreTests(ITestOutputHelper output)
    : FileFactoryWorkflowInstanceStoreTests(output, "Xml", dir => dir);

// ---- live --------------------------------------------------------------------------------------------------------------

/// <summary>A live backend: skipped without its variable, failed under <c>BIRKO_REQUIRE_LIVE</c>.</summary>
public abstract class LiveFactoryWorkflowInstanceStoreTests(ITestOutputHelper output) : FactoryWorkflowInstanceStoreContractTests(output)
{
    protected abstract string Variable { get; }

    protected static string? Env(string name) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } v ? v : null;

    /// <summary>One name per test process for the document backends' database or index prefix.</summary>
    protected static readonly string RunName = "t1032" + Guid.NewGuid().ToString("N")[..12];

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<Type, IStoreFactory> Factories = new();

    protected abstract IStoreFactory CreateFactory();

    protected sealed override IStoreFactory Factory() => Factories.GetOrAdd(GetType(), _ => CreateFactory());

    protected override bool Ready() => LiveGate(Variable);
}

public sealed class PostgreSqlFactoryWorkflowInstanceStoreTests(ITestOutputHelper output) : LiveFactoryWorkflowInstanceStoreTests(output)
{
    protected override string Variable => "BIRKO_PG_HOST";

    protected override IStoreFactory CreateFactory() => StoreFactory.Create("PostgreSQL",
        $"Host={Env("BIRKO_PG_HOST")};Port={Env("BIRKO_PG_PORT") ?? "5432"};Username={Env("BIRKO_PG_USER") ?? "postgres"};"
        + $"Password={Env("BIRKO_PG_PASSWORD") ?? "postgres"};Database={LiveDatabase.Name("PG")}", All);
}

public sealed class MySqlFactoryWorkflowInstanceStoreTests(ITestOutputHelper output) : LiveFactoryWorkflowInstanceStoreTests(output)
{
    protected override string Variable => "BIRKO_MYSQL_HOST";

    protected override IStoreFactory CreateFactory() => StoreFactory.Create("MySQL",
        $"Server={Env("BIRKO_MYSQL_HOST")};Port={Env("BIRKO_MYSQL_PORT") ?? "3306"};User ID={Env("BIRKO_MYSQL_USER") ?? "root"};"
        + $"Password={Env("BIRKO_MYSQL_PASSWORD") ?? "root"};Database={LiveDatabase.Name("MYSQL")}", All);

    // MySQL's DATETIME keeps whole seconds unless declared otherwise, so the ordering facts need a second between saves.
    protected override TimeSpan TimestampStep => TimeSpan.FromMilliseconds(1100);
}

public sealed class MSSqlFactoryWorkflowInstanceStoreTests(ITestOutputHelper output) : LiveFactoryWorkflowInstanceStoreTests(output)
{
    protected override string Variable => "BIRKO_MSSQL_HOST";

    protected override IStoreFactory CreateFactory() => StoreFactory.Create("MSSql",
        $"Data Source={Env("BIRKO_MSSQL_HOST")},{Env("BIRKO_MSSQL_PORT") ?? "1433"};Initial Catalog={LiveDatabase.Name("MSSQL")};"
        + $"User ID={Env("BIRKO_MSSQL_USER") ?? "sa"};Password={Env("BIRKO_MSSQL_PASSWORD") ?? "Birko!Passw0rd"};"
        + "Encrypt=False;Trust Server Certificate=True", All);
}

public sealed class MongoDBFactoryWorkflowInstanceStoreTests(ITestOutputHelper output) : LiveFactoryWorkflowInstanceStoreTests(output)
{
    protected override string Variable => "BIRKO_MONGO_HOST";

    protected override IStoreFactory CreateFactory() => StoreFactory.Create("MongoDB",
        $"mongodb://{Env("BIRKO_MONGO_HOST")}:{Env("BIRKO_MONGO_PORT") ?? "27017"}/{RunName}", All);
}

public sealed class ElasticSearchFactoryWorkflowInstanceStoreTests(ITestOutputHelper output) : LiveFactoryWorkflowInstanceStoreTests(output)
{
    protected override string Variable => "BIRKO_ES_URL";

    protected override IStoreFactory CreateFactory()
        => StoreFactory.Create("ElasticSearch", $"Url={Env("BIRKO_ES_URL")};IndexPrefix={RunName}", All);
}

public sealed class RavenDBFactoryWorkflowInstanceStoreTests(ITestOutputHelper output) : LiveFactoryWorkflowInstanceStoreTests(output)
{
    protected override string Variable => "BIRKO_RAVEN_URL";

    protected override IStoreFactory CreateFactory()
        => StoreFactory.Create("RavenDB", $"Url={Env("BIRKO_RAVEN_URL")};Database={RunName}", All);

    /// <summary>
    /// Inside a unit of work, whose session saves only at commit: a first save is a plain create (TASK-1093's merge gate),
    /// and a save over a stored instance is decided now and written at commit (TASK-1096: it was refused).
    /// </summary>
    [Fact]
    public async Task Inside_a_unit_of_work_a_first_save_creates_and_a_save_over_a_stored_one_applies_at_commit()
    {
        if (!Ready()) return;
        var store = new FactoryWorkflowInstanceStore<OrderData>(Factory());
        using var documents = new Raven.Client.Documents.DocumentStore { Urls = new[] { Env("BIRKO_RAVEN_URL")! }, Database = RunName }.Initialize();
        var instance = Birko.Workflow.Execution.WorkflowInstance<OrderData>.Restore(Guid.NewGuid(), "Draft", WorkflowStatus.Active, new OrderData { OrderId = "UOW" });

        await using (var uow = new Birko.Data.RavenDB.UnitOfWork.RavenDbUnitOfWork(documents))
        {
            await uow.BeginAsync();
            await store.SaveAsync("OrderApproval", instance);
            await uow.CommitAsync();
        }
        instance.Version.Should().Be(1);

        instance.Data.OrderId = "UOW-2";
        await using (var uow = new Birko.Data.RavenDB.UnitOfWork.RavenDbUnitOfWork(documents))
        {
            await uow.BeginAsync();
            await store.SaveAsync("OrderApproval", instance);
            (await store.LoadAsync(instance.InstanceGuid))!.Data.OrderId.Should().Be("UOW-2", "the unit of work's session sees its own write");
            await uow.CommitAsync();
        }

        var stored = (await store.LoadAsync(instance.InstanceGuid))!;
        stored.Data.OrderId.Should().Be("UOW-2");
        stored.Version.Should().Be(2);
    }
}

public sealed class CosmosDBFactoryWorkflowInstanceStoreTests(ITestOutputHelper output) : LiveFactoryWorkflowInstanceStoreTests(output)
{
    protected override string Variable => "BIRKO_COSMOS_CONNECTION";

    protected override IStoreFactory CreateFactory()
    {
        var mode = Env("BIRKO_COSMOS_CONNECTION_MODE") is { } m ? $";ConnectionMode={m}" : "";
        return StoreFactory.Create("CosmosDB", $"{Env("BIRKO_COSMOS_CONNECTION")!.TrimEnd(';')};Database={RunName}{mode}", All);
    }
}
