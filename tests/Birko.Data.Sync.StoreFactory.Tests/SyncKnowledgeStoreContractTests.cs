using Birko.Data.CosmosDB.Stores;
using Birko.Data.ElasticSearch.Stores;
using Birko.Data.InMemory.Stores;
using Birko.Data.JSON.Stores;
using Birko.Data.Models;
using Birko.Data.MongoDB.Stores;
using Birko.Data.RavenDB.Stores;
using Birko.Data.SQL.MSSql.Stores;
using Birko.Data.SQL.MySQL.Stores;
using Birko.Data.SQL.PostgreSQL.Stores;
using Birko.Data.SQL.SqLite.Stores;
using Birko.Data.Stores;
using Birko.Data.Sync;
using Birko.Data.Sync.Models;
using Birko.Data.Sync.Stores;
using Birko.Data.XML.Stores;
using Birko.Tests.Shared;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.Sync.StoreFactory.Tests;

/// <summary>
/// TASK-1041 — <see cref="AsyncSyncKnowledgeStore"/> over each backend's <see cref="IStoreFactory"/>. The knowledge cases
/// are the ones the seven deleted <c>Birko.Data.Sync.&lt;backend&gt;</c> suites pinned (last sync time, stamping, scope
/// isolation, deletion flags); the two engine cases run <see cref="AsyncSyncProvider{TStore, T, TKnowledge}"/> over
/// in-memory local and remote stores with the knowledge on the backend under test. Each test starts from an empty store.
/// </summary>
public abstract class SyncKnowledgeStoreContract : IAsyncLifetime
{
    protected static readonly Action<StoreProviders> All = p => p
        .AddInMemory().AddJson().AddXml().AddSqLite().AddPostgreSQL().AddMySQL().AddMSSql()
        .AddMongoDB().AddElasticSearch().AddRavenDB().AddCosmosDB();

    protected abstract bool Ready();

    protected abstract IStoreFactory Factory();

    private AsyncSyncKnowledgeStore Knowledge() => new(Factory());

    public async Task InitializeAsync()
    {
        if (!Ready()) return;
        var store = Knowledge();
        await store.DestroyAsync();
        await store.InitAsync();
    }

    public async Task DisposeAsync()
    {
        if (!Ready()) return;
        await Knowledge().DestroyAsync();
    }

    public class Note : AbstractModel
    {
        public string? Text { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    private static readonly SyncOptions Items = new() { Scope = "items" };

    private async Task<SyncKnowledgeItem> SeedAsync(AsyncSyncKnowledgeStore store, string scope, DateTime at)
    {
        var item = store.CreateKnowledgeItem(Guid.NewGuid(), "l", "r", new SyncOptions { Scope = scope });
        item.LastSyncedAt = at;
        await store.CreateAsync(item);
        return item;
    }

    // ---- knowledge ----------------------------------------------------------------------------------------------------

    [Fact]
    public void CreateKnowledgeItem_records_both_versions_and_derives_the_deletion_flags()
    {
        if (!Ready()) return;
        var store = Knowledge();
        var entity = Guid.NewGuid();

        var both = store.CreateKnowledgeItem(entity, "local", "remote", Items);
        var localGone = store.CreateKnowledgeItem(entity, null, "remote", Items);
        var remoteGone = store.CreateKnowledgeItem(entity, "local", "", Items);

        both.EntityGuid.Should().Be(entity);
        both.Scope.Should().Be("items");
        both.Guid.Should().NotBeNull().And.NotBe(entity, "the record has a key of its own");
        (both.LocalVersion, both.RemoteVersion, both.IsLocalDeleted, both.IsRemoteDeleted).Should().Be(("local", "remote", false, false));
        localGone.IsLocalDeleted.Should().BeTrue();
        remoteGone.IsRemoteDeleted.Should().BeTrue();
    }

    [Fact]
    public async Task The_last_sync_time_is_the_latest_in_the_scope_and_null_for_an_unknown_one()
    {
        if (!Ready()) return;
        var store = Knowledge();
        var t = new DateTime(2026, 11, 30, 10, 0, 0, DateTimeKind.Utc); // UTC, as the engine stamps (DateTime.UtcNow)
        await SeedAsync(store, "items", t);
        await SeedAsync(store, "items", t.AddHours(2));
        await SeedAsync(store, "other", t.AddHours(5));

        (await store.GetLastSyncTimeAsync("items", default)).Should().Be(t.AddHours(2));
        (await store.GetLastSyncTimeAsync("unknown", default)).Should().BeNull();
    }

    [Fact]
    public async Task Stamping_a_scope_updates_every_row_in_it_and_no_other()
    {
        if (!Ready()) return;
        var store = Knowledge();
        var t = new DateTime(2026, 11, 30, 10, 0, 0, DateTimeKind.Utc); // UTC, as the engine stamps (DateTime.UtcNow)
        await SeedAsync(store, "items", t);
        await SeedAsync(store, "items", t.AddHours(1));
        var other = await SeedAsync(store, "other", t);
        var stamp = t.AddDays(1);

        (await store.SetLastSyncTimeAsync("items", stamp, default)).Should().Be(stamp);

        (await store.ReadAsync(x => x.Scope == "items", null, null, null)).Should().OnlyContain(x => x.LastSyncedAt == stamp);
        (await store.ReadAsync(other.Guid!.Value))!.LastSyncedAt.Should().Be(t);
        (await store.GetLastSyncTimeAsync("items", default)).Should().Be(stamp);
    }

    [Fact]
    public async Task Stamping_an_empty_scope_persists_nothing_and_reports_null()
    {
        if (!Ready()) return;
        var store = Knowledge();

        (await store.SetLastSyncTimeAsync("empty", DateTime.UtcNow, default)).Should().BeNull();
        (await store.GetLastSyncTimeAsync("empty", default)).Should().BeNull();
    }

    [Fact]
    public async Task Stamping_with_no_time_changes_nothing()
    {
        if (!Ready()) return;
        var store = Knowledge();
        var t = new DateTime(2026, 11, 30, 10, 0, 0, DateTimeKind.Utc); // UTC, as the engine stamps (DateTime.UtcNow)
        await SeedAsync(store, "items", t);

        (await store.SetLastSyncTimeAsync("items", null, default)).Should().BeNull();
        (await store.GetLastSyncTimeAsync("items", default)).Should().Be(t);
    }

    // ---- through the sync engine -----------------------------------------------------------------------------------

    [Fact]
    public async Task A_second_run_updates_the_knowledge_the_first_run_created()
    {
        if (!Ready()) return;
        var local = new AsyncInMemoryStore<Note>();
        var remote = new AsyncInMemoryStore<Note>();
        var knowledge = Knowledge();
        var note = new Note { Guid = Guid.NewGuid(), Text = "a", UpdatedAt = new DateTime(2026, 10, 15, 8, 0, 0, DateTimeKind.Utc) };
        await remote.CreateAsync(note);
        var provider = new AsyncSyncProvider<IAsyncBulkStore<Note>, Note, SyncKnowledgeItem>(local, remote, knowledge);

        var first = await provider.SyncAsync(new SyncOptions { Scope = "notes" });
        first.Errors.Select(e => e.Message + ": " + e.Details).Should().BeEmpty();
        var changed = (await remote.ReadAsync(note.Guid!.Value))!;
        changed.Text = "b";
        changed.UpdatedAt = changed.UpdatedAt.AddHours(1);
        await remote.UpdateAsync(changed);
        var second = await provider.SyncAsync(new SyncOptions { Scope = "notes" });

        second.Errors.Select(e => e.Message + ": " + e.Details).Should().BeEmpty();
        (await local.ReadAsync(note.Guid!.Value))!.Text.Should().Be("b");
        var rows = (await knowledge.ReadAsync(x => x.Scope == "notes", null, null, null)).Where(x => x.EntityGuid == note.Guid).ToList();
        rows.Should().ContainSingle("the second run updates the row, not a second one");
        rows[0].RemoteVersion.Should().Be(changed.UpdatedAt.ToString("O"));
    }

    [Fact]
    public async Task A_scope_whose_first_run_wrote_no_knowledge_is_not_initial_afterwards()
    {
        if (!Ready()) return;
        var local = new AsyncInMemoryStore<Note>();
        var remote = new AsyncInMemoryStore<Note>();
        var note = new Note { Guid = Guid.NewGuid(), Text = "written offline", UpdatedAt = new DateTime(2026, 10, 15, 8, 0, 0, DateTimeKind.Utc) };
        await local.CreateAsync(note);
        var provider = new AsyncSyncProvider<IAsyncBulkStore<Note>, Note, SyncKnowledgeItem>(local, remote, Knowledge());

        var first = await provider.SyncAsync(new SyncOptions { Scope = "notes" });
        var second = await provider.SyncAsync(new SyncOptions { Scope = "notes" });

        first.IsInitialSync.Should().BeTrue();
        second.IsInitialSync.Should().BeFalse("the first run happened");
        (await remote.ReadAsync(note.Guid!.Value)).Should().NotBeNull("the second run uploads the local item");
    }
}

// ---- offline -------------------------------------------------------------------------------------------------------------

public sealed class InMemorySyncKnowledgeStoreTests : SyncKnowledgeStoreContract
{
    private readonly IStoreFactory _factory = Birko.Data.Stores.StoreFactory.Create("InMemory", null, All);
    protected override bool Ready() => true;
    protected override IStoreFactory Factory() => _factory;
}

/// <summary>A file-backed backend: a folder (or database file) of its own per test.</summary>
public abstract class FileSyncKnowledgeStoreTests : SyncKnowledgeStoreContract, IDisposable
{
    private readonly string _dir;
    private readonly IStoreFactory _factory;

    protected FileSyncKnowledgeStoreTests(string backend, Func<string, string> location)
    {
        _dir = TestTempDirectory.Create("task1041-sync-" + backend.ToLowerInvariant());
        _factory = Birko.Data.Stores.StoreFactory.Create(backend, location(_dir), All);
    }

    protected override bool Ready() => true;
    protected override IStoreFactory Factory() => _factory;

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        TestTempDirectory.Delete(_dir);
    }
}

public sealed class SqLiteSyncKnowledgeStoreTests() : FileSyncKnowledgeStoreTests("SqLite", dir => Path.Combine(dir, "sync.db"));

public sealed class JsonSyncKnowledgeStoreTests() : FileSyncKnowledgeStoreTests("Json", dir => dir);

public sealed class XmlSyncKnowledgeStoreTests() : FileSyncKnowledgeStoreTests("Xml", dir => dir);

// ---- live ----------------------------------------------------------------------------------------------------------------

/// <summary>A live backend: skipped without its variable, failed under <c>BIRKO_REQUIRE_LIVE</c>.</summary>
public abstract class LiveSyncKnowledgeStoreTests(ITestOutputHelper output) : SyncKnowledgeStoreContract
{
    protected abstract string Variable { get; }

    protected static string? Env(string name) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } v ? v : null;

    protected static readonly string RunName = "t1041" + Guid.NewGuid().ToString("N")[..12];

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<Type, IStoreFactory> Factories = new();

    protected abstract IStoreFactory CreateFactory();

    protected sealed override IStoreFactory Factory() => Factories.GetOrAdd(GetType(), _ => CreateFactory());

    protected override bool Ready()
    {
        if (Env(Variable) != null) return true;
        if (Env("BIRKO_REQUIRE_LIVE") != null)
            throw new InvalidOperationException($"{Variable} is not set but BIRKO_REQUIRE_LIVE is.");
        output.WriteLine($"SKIPPED: {Variable} not set.");
        return false;
    }
}

public sealed class PostgreSqlSyncKnowledgeStoreTests(ITestOutputHelper output) : LiveSyncKnowledgeStoreTests(output)
{
    protected override string Variable => "BIRKO_PG_HOST";

    protected override IStoreFactory CreateFactory() => Birko.Data.Stores.StoreFactory.Create("PostgreSQL",
        $"Host={Env("BIRKO_PG_HOST")};Port={Env("BIRKO_PG_PORT") ?? "5432"};Username={Env("BIRKO_PG_USER") ?? "postgres"};"
        + $"Password={Env("BIRKO_PG_PASSWORD") ?? "postgres"};Database={LiveDatabase.Name("PG")}", All);
}

public sealed class MySqlSyncKnowledgeStoreTests(ITestOutputHelper output) : LiveSyncKnowledgeStoreTests(output)
{
    protected override string Variable => "BIRKO_MYSQL_HOST";

    protected override IStoreFactory CreateFactory() => Birko.Data.Stores.StoreFactory.Create("MySQL",
        $"Server={Env("BIRKO_MYSQL_HOST")};Port={Env("BIRKO_MYSQL_PORT") ?? "3306"};User ID={Env("BIRKO_MYSQL_USER") ?? "root"};"
        + $"Password={Env("BIRKO_MYSQL_PASSWORD") ?? "root"};Database={LiveDatabase.Name("MYSQL")}", All);
}

public sealed class MSSqlSyncKnowledgeStoreTests(ITestOutputHelper output) : LiveSyncKnowledgeStoreTests(output)
{
    protected override string Variable => "BIRKO_MSSQL_HOST";

    protected override IStoreFactory CreateFactory() => Birko.Data.Stores.StoreFactory.Create("MSSql",
        $"Data Source={Env("BIRKO_MSSQL_HOST")},{Env("BIRKO_MSSQL_PORT") ?? "1433"};Initial Catalog={LiveDatabase.Name("MSSQL")};"
        + $"User ID={Env("BIRKO_MSSQL_USER") ?? "sa"};Password={Env("BIRKO_MSSQL_PASSWORD") ?? "Birko!Passw0rd"};"
        + "Encrypt=False;Trust Server Certificate=True", All);
}

public sealed class MongoDBSyncKnowledgeStoreTests(ITestOutputHelper output) : LiveSyncKnowledgeStoreTests(output)
{
    protected override string Variable => "BIRKO_MONGO_HOST";

    protected override IStoreFactory CreateFactory() => Birko.Data.Stores.StoreFactory.Create("MongoDB",
        $"mongodb://{Env("BIRKO_MONGO_HOST")}:{Env("BIRKO_MONGO_PORT") ?? "27017"}/{RunName}", All);
}

public sealed class ElasticSearchSyncKnowledgeStoreTests(ITestOutputHelper output) : LiveSyncKnowledgeStoreTests(output)
{
    protected override string Variable => "BIRKO_ES_URL";

    protected override IStoreFactory CreateFactory()
        => Birko.Data.Stores.StoreFactory.Create("ElasticSearch", $"Url={Env("BIRKO_ES_URL")};IndexPrefix={RunName}", All);
}

public sealed class RavenDBSyncKnowledgeStoreTests(ITestOutputHelper output) : LiveSyncKnowledgeStoreTests(output)
{
    protected override string Variable => "BIRKO_RAVEN_URL";

    protected override IStoreFactory CreateFactory()
        => Birko.Data.Stores.StoreFactory.Create("RavenDB", $"Url={Env("BIRKO_RAVEN_URL")};Database={RunName}", All);
}

public sealed class CosmosDBSyncKnowledgeStoreTests(ITestOutputHelper output) : LiveSyncKnowledgeStoreTests(output)
{
    protected override string Variable => "BIRKO_COSMOS_CONNECTION";

    protected override IStoreFactory CreateFactory()
    {
        var mode = Env("BIRKO_COSMOS_CONNECTION_MODE") is { } m ? $";ConnectionMode={m}" : "";
        return Birko.Data.Stores.StoreFactory.Create("CosmosDB", $"{Env("BIRKO_COSMOS_CONNECTION")!.TrimEnd(';')};Database={RunName}{mode}", All);
    }
}
