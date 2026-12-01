using System;
using System.Threading.Tasks;
using Birko.Configuration;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.MSSql.Stores;
using Birko.Data.SQL.MySQL.Stores;
using Birko.Data.SQL.PostgreSQL.Stores;
using Birko.Data.SQL.SqLite.Stores;
using Birko.Data.SQL.Stores;
using Birko.Tests.Shared;
using Birko.Tests.Shared.Workflow;
using Birko.Workflow.Core;
using Birko.Workflow.SQL.Models;
using Xunit.Abstractions;

namespace Birko.Workflow.SQL.Tests;

/// <summary>
/// TASK-446 — the shared <see cref="WorkflowInstanceStoreContract"/> on the SQL store, once per provider. SQLite runs
/// offline in a file of its own per fact; PostgreSQL, MySQL and SQL Server run against <c>BIRKO_*_HOST</c> in this
/// process's database (<see cref="LiveDatabase"/>), with the table dropped and recreated around every fact, since every
/// fact counts the rows it sees.
/// </summary>
/// <remarks>
/// The stores are built through the store constructor because <c>SqLiteSettings</c> is a <c>PasswordSettings</c>, not a
/// <c>SqlSettings</c>, so the instance store's settings constructor cannot take it.
/// </remarks>
public abstract class SqlWorkflowInstanceStoreContractTests<DB> : WorkflowInstanceStoreContract where DB : AbstractConnector
{
    protected SqlWorkflowInstanceStoreContractTests(ITestOutputHelper output) : base(output) { }

    /// <summary>The server's host variable, or null for an offline provider.</summary>
    protected abstract string? HostVariable { get; }

    protected abstract PasswordSettings Settings();

    private bool Configured => HostVariable == null || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(HostVariable));

    protected override bool Ready() => HostVariable == null || LiveGate(HostVariable);

    private AsyncDataBaseBulkStore<DB, WorkflowInstanceModel> RawStore()
    {
        var store = new AsyncDataBaseBulkStore<DB, WorkflowInstanceModel>();
        store.SetSettings(Settings());
        return store;
    }

    public override async Task InitializeAsync()
    {
        if (!Configured) return;
        await RawStore().DestroyAsync();
        await RawStore().InitAsync();
    }

    public override async Task DisposeAsync()
    {
        if (!Configured) return;
        await RawStore().DestroyAsync();
    }

    protected override IWorkflowInstanceStore<T> StoreFor<T>() => new SqlWorkflowInstanceStore<DB, T>(RawStore());

    protected override async Task<RawRow?> RawRowAsync(Guid id)
    {
        var m = await RawStore().ReadFirstAsync(x => x.Guid == id);
        return m == null ? null : new RawRow(m.WorkflowName, m.CurrentState, m.Status, m.DataJson);
    }
}

public sealed class SqLiteWorkflowInstanceStoreContractTests : SqlWorkflowInstanceStoreContractTests<SqLiteConnector>
{
    private readonly string _dir = TestTempDirectory.Create("birko-wf-sqlite");

    public SqLiteWorkflowInstanceStoreContractTests(ITestOutputHelper output) : base(output) { }

    protected override string? HostVariable => null;

    protected override PasswordSettings Settings() => new SqLiteSettings(_dir, "workflow.db");

    public override async Task DisposeAsync()
    {
        await base.DisposeAsync();
        TestTempDirectory.Delete(_dir);
    }
}

public sealed class PostgreSqlWorkflowInstanceStoreContractTests(ITestOutputHelper output)
    : SqlWorkflowInstanceStoreContractTests<PostgreSQLConnector>(output)
{
    protected override string? HostVariable => "BIRKO_PG_HOST";

    protected override PasswordSettings Settings() => new PostgreSqlSettings(
        Environment.GetEnvironmentVariable("BIRKO_PG_HOST")!,
        LiveDatabase.Name("PG"),
        Environment.GetEnvironmentVariable("BIRKO_PG_USER") ?? "postgres",
        Environment.GetEnvironmentVariable("BIRKO_PG_PASSWORD") ?? "postgres")
    { Port = int.TryParse(Environment.GetEnvironmentVariable("BIRKO_PG_PORT"), out var p) ? p : 5432 };
}

public sealed class MySqlWorkflowInstanceStoreContractTests(ITestOutputHelper output)
    : SqlWorkflowInstanceStoreContractTests<MySQLConnector>(output)
{
    protected override string? HostVariable => "BIRKO_MYSQL_HOST";

    protected override PasswordSettings Settings() => new MySqlSettings(
        Environment.GetEnvironmentVariable("BIRKO_MYSQL_HOST")!,
        LiveDatabase.Name("MYSQL"),
        Environment.GetEnvironmentVariable("BIRKO_MYSQL_USER") ?? "root",
        Environment.GetEnvironmentVariable("BIRKO_MYSQL_PASSWORD") ?? "root",
        int.TryParse(Environment.GetEnvironmentVariable("BIRKO_MYSQL_PORT"), out var p) ? p : 3306);
}

public sealed class MSSqlWorkflowInstanceStoreContractTests(ITestOutputHelper output)
    : SqlWorkflowInstanceStoreContractTests<MSSqlConnector>(output)
{
    protected override string? HostVariable => "BIRKO_MSSQL_HOST";

    protected override PasswordSettings Settings() => new MSSqlSettings(
        Environment.GetEnvironmentVariable("BIRKO_MSSQL_HOST")!,
        LiveDatabase.Name("MSSQL"),
        Environment.GetEnvironmentVariable("BIRKO_MSSQL_USER") ?? "sa",
        Environment.GetEnvironmentVariable("BIRKO_MSSQL_PASSWORD") ?? "Birko!Passw0rd",
        int.TryParse(Environment.GetEnvironmentVariable("BIRKO_MSSQL_PORT"), out var p) ? p : 1433)
    { TrustServerCertificate = true };
}
