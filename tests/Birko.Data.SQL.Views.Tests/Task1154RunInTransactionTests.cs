using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Birko.Configuration;
using Birko.Data.Models;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.MSSql.Stores;
using Birko.Data.SQL.MySQL.Stores;
using Birko.Data.SQL.PostgreSQL.Stores;
using Birko.Data.SQL.SqLite.Stores;
using Birko.Data.SQL.Stores;
using Birko.Data.SQL.UnitOfWork;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.SQL.Views.Tests;

[Table("T1154Rows")]
public class T1154Row : AbstractModel
{
    public int N { get; set; }
}

/// <summary>
/// TASK-1154 (asked by FinStat): <c>RunInTransactionAsync</c> gives several statements ONE connection and ONE transaction —
/// a temporary table created by one is read by the next — joining an open <c>SqlUnitOfWork</c>, and publishing its
/// transaction so a store with the same settings joins it (rule 6) and its lazy schema-ensure participates (rule 7).
/// Before, FinStat opened its own connection from <c>CreateConnection(settings)</c>: no public entry point existed.
/// </summary>
public abstract class Task1154RunInTransactionTestsBase : IDisposable
{
    protected readonly ITestOutputHelper Output;
    protected Task1154RunInTransactionTestsBase(ITestOutputHelper output) => Output = output;

    protected abstract string? HostVariable { get; }
    protected abstract PasswordSettings Settings();
    protected abstract (Func<T1154Row, Task> Create, Func<Task<List<T1154Row>>> ReadAll, AbstractConnector Connector) Store(PasswordSettings settings);
    /// <summary>The provider's temporary table: a name and its CREATE statement.</summary>
    protected abstract (string Name, string Create) TempTable(string suffix);

    private AbstractConnector? _connector;

    private bool Live()
    {
        if (HostVariable == null || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(HostVariable))) return true;
        var message = $"SKIPPED: set {HostVariable} to run these live tests; set BIRKO_REQUIRE_LIVE to make its absence a failure.";
        Output.WriteLine(message);
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE"))) throw new InvalidOperationException(message);
        return false;
    }

    private (Func<T1154Row, Task> Create, Func<Task<List<T1154Row>>> ReadAll, AbstractConnector Connector) Fresh(bool dropTable = true)
    {
        var store = Store(Settings());
        _connector = store.Connector;
        if (dropTable) { try { store.Connector.DropTable(new[] { typeof(T1154Row) }); } catch { } }
        return store;
    }

    private static async Task<object?> Run(SqlTransactionContext context, string sql, bool scalar = false)
    {
        await using var command = context.Connection.CreateCommand();
        command.Transaction = context.Transaction;
        command.CommandText = sql;
        return scalar ? await command.ExecuteScalarAsync() : await command.ExecuteNonQueryAsync();
    }

    [Fact]
    public async Task Statements_in_one_body_share_the_connection_a_temporary_table_lives_on()
    {
        if (!Live()) return;
        var store = Fresh();
        var temp = TempTable(Guid.NewGuid().ToString("N")[..8]);

        var count = await store.Connector.RunInTransactionAsync(async context =>
        {
            await Run(context, temp.Create);
            await Run(context, $"INSERT INTO {temp.Name} (n) VALUES (1)");
            await Run(context, $"INSERT INTO {temp.Name} (n) VALUES (2)");
            await Run(context, $"INSERT INTO {temp.Name} (n) VALUES (3)");
            var counted = Convert.ToInt64(await Run(context, $"SELECT COUNT(*) FROM {temp.Name}", scalar: true));
            await Run(context, $"DROP TABLE {temp.Name}");
            return counted;
        });

        count.Should().Be(3, "each statement ran on the connection the temporary table was created on");
    }

    [Fact]
    public async Task A_store_write_inside_the_body_commits_with_it_and_rolls_back_with_it()
    {
        if (!Live()) return;
        var store = Fresh();
        await store.ReadAll(); // the table exists before either body

        await store.Connector.RunInTransactionAsync(async _ => await store.Create(new T1154Row { N = 1 }));
        var failing = () => store.Connector.RunInTransactionAsync(async _ =>
        {
            await store.Create(new T1154Row { N = 2 });
            throw new InvalidOperationException("the body failed after the store wrote");
        });

        await failing.Should().ThrowAsync<InvalidOperationException>();
        (await store.ReadAll()).Select(r => r.N).Should().Equal(new[] { 1 },
            "the store joined the body's transaction: committed with the first, rolled back with the second (rule 6)");
    }

    [Fact]
    public async Task Inside_a_unit_of_work_the_body_joins_it_and_its_rollback_undoes_the_body()
    {
        if (!Live()) return;
        var store = Fresh();
        await store.ReadAll();
        var settings = Settings();

        await using (var work = new SqlUnitOfWork(store.Connector, settings))
        {
            await work.BeginAsync();
            await store.Connector.RunInTransactionAsync(async context =>
            {
                context.Connection.Should().BeSameAs(work.Context!.Connection, "the body runs on the unit of work's connection");
                context.Transaction.Should().BeSameAs(work.Context!.Transaction);
                await Run(context, $"INSERT INTO {store.Connector.QuoteIdentifier("T1154Rows")} (N, Guid) VALUES (5, {GuidLiteral(Guid.NewGuid())})");
            });
            await work.RollbackAsync();
        }

        (await store.ReadAll()).Should().BeEmpty("the unit of work's rollback undid the body, which did not commit on its own");
    }

    [Fact]
    public async Task A_store_first_initialised_inside_a_failed_body_still_works_afterwards()
    {
        if (!Live()) return;
        var store = Fresh();

        var failing = () => store.Connector.RunInTransactionAsync(async _ =>
        {
            await store.Create(new T1154Row { N = 7 }); // the store's lazy schema-ensure runs here, inside the body
            throw new InvalidOperationException("rolled back");
        });
        await failing.Should().ThrowAsync<InvalidOperationException>();

        await store.Create(new T1154Row { N = 8 });
        (await store.ReadAll()).Select(r => r.N).Should().Equal(new[] { 8 },
            "a rolled-back schema-ensure is not remembered as done (rule 7), and the rolled-back row is gone");
    }

    /// <summary>A Guid as the provider stores it, for the raw insert inside the unit of work.</summary>
    protected virtual string GuidLiteral(Guid guid) => $"'{guid}'";

    public virtual void Dispose()
    {
        try { _connector?.DropTable(new[] { typeof(T1154Row) }); } catch { }
    }
}

public sealed class SqliteTask1154RunInTransactionTests : Task1154RunInTransactionTestsBase
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "birko-t1154-" + Guid.NewGuid().ToString("N"));
    private SqLiteSettings? _settings;
    public SqliteTask1154RunInTransactionTests(ITestOutputHelper output) : base(output) => Directory.CreateDirectory(_root);
    protected override string? HostVariable => null;
    protected override PasswordSettings Settings() => _settings ??= new SqLiteSettings(_root, "t1154.db");
    protected override (Func<T1154Row, Task>, Func<Task<List<T1154Row>>>, AbstractConnector) Store(PasswordSettings settings)
    {
        var s = new AsyncSQLiteStore<T1154Row>(); s.SetSettings(settings);
        return (r => s.CreateAsync(r), async () => (await s.ReadAsync()).ToList(), s.Connector!);
    }
    protected override (string, string) TempTable(string suffix) => ($"t1154_tmp_{suffix}", $"CREATE TEMP TABLE t1154_tmp_{suffix} (n INTEGER)");
    public override void Dispose()
    {
        base.Dispose();
        if (_settings != null) Microsoft.Data.Sqlite.SqliteConnection.ClearPool(new Microsoft.Data.Sqlite.SqliteConnection(_settings.GetConnectionString()));
        try { Directory.Delete(_root, true); } catch { }
    }
}

public sealed class PostgreSqlTask1154RunInTransactionTests : Task1154RunInTransactionTestsBase
{
    public PostgreSqlTask1154RunInTransactionTests(ITestOutputHelper output) : base(output) { }
    protected override string? HostVariable => "BIRKO_PG_HOST";
    protected override PasswordSettings Settings() => new PostgreSqlSettings(Environment.GetEnvironmentVariable("BIRKO_PG_HOST")!,
        LiveDatabase.Name("PG"),
        Environment.GetEnvironmentVariable("BIRKO_PG_USER") ?? "postgres",
        Environment.GetEnvironmentVariable("BIRKO_PG_PASSWORD") ?? "postgres")
    { Port = int.TryParse(Environment.GetEnvironmentVariable("BIRKO_PG_PORT"), out var p) ? p : 5432 };
    protected override (Func<T1154Row, Task>, Func<Task<List<T1154Row>>>, AbstractConnector) Store(PasswordSettings settings)
    {
        var s = new AsyncPostgreSQLStore<T1154Row>(); s.SetSettings(settings);
        return (r => s.CreateAsync(r), async () => (await s.ReadAsync()).ToList(), s.Connector!);
    }
    protected override (string, string) TempTable(string suffix) => ($"t1154_tmp_{suffix}", $"CREATE TEMP TABLE t1154_tmp_{suffix} (n INT) ON COMMIT DROP");
    protected override string GuidLiteral(Guid guid) => $"'{guid}'::uuid";
}

public sealed class MySqlTask1154RunInTransactionTests : Task1154RunInTransactionTestsBase
{
    public MySqlTask1154RunInTransactionTests(ITestOutputHelper output) : base(output) { }
    protected override string? HostVariable => "BIRKO_MYSQL_HOST";
    protected override PasswordSettings Settings() => new MySqlSettings(Environment.GetEnvironmentVariable("BIRKO_MYSQL_HOST")!,
        LiveDatabase.Name("MYSQL"),
        Environment.GetEnvironmentVariable("BIRKO_MYSQL_USER") ?? "root",
        Environment.GetEnvironmentVariable("BIRKO_MYSQL_PASSWORD") ?? "root")
    { Port = int.TryParse(Environment.GetEnvironmentVariable("BIRKO_MYSQL_PORT"), out var p) ? p : 3306 };
    protected override (Func<T1154Row, Task>, Func<Task<List<T1154Row>>>, AbstractConnector) Store(PasswordSettings settings)
    {
        var s = new AsyncMySQLStore<T1154Row>(); s.SetSettings(settings);
        return (r => s.CreateAsync(r), async () => (await s.ReadAsync()).ToList(), s.Connector!);
    }
    protected override (string, string) TempTable(string suffix) => ($"t1154_tmp_{suffix}", $"CREATE TEMPORARY TABLE t1154_tmp_{suffix} (n INT)");
}

public sealed class MSSqlTask1154RunInTransactionTests : Task1154RunInTransactionTestsBase
{
    public MSSqlTask1154RunInTransactionTests(ITestOutputHelper output) : base(output) { }
    protected override string? HostVariable => "BIRKO_MSSQL_HOST";
    protected override PasswordSettings Settings() => new MSSqlSettings(Environment.GetEnvironmentVariable("BIRKO_MSSQL_HOST")!,
        LiveDatabase.Name("MSSQL"),
        Environment.GetEnvironmentVariable("BIRKO_MSSQL_USER") ?? "sa",
        Environment.GetEnvironmentVariable("BIRKO_MSSQL_PASSWORD") ?? "Birko!Passw0rd",
        int.TryParse(Environment.GetEnvironmentVariable("BIRKO_MSSQL_PORT"), out var p) ? p : 1433)
    { TrustServerCertificate = true };
    protected override (Func<T1154Row, Task>, Func<Task<List<T1154Row>>>, AbstractConnector) Store(PasswordSettings settings)
    {
        var s = new AsyncMSSqlStore<T1154Row>(); s.SetSettings(settings);
        return (r => s.CreateAsync(r), async () => (await s.ReadAsync()).ToList(), s.Connector!);
    }
    protected override (string, string) TempTable(string suffix) => ($"#t1154_tmp_{suffix}", $"CREATE TABLE #t1154_tmp_{suffix} (n INT)");
}
