using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.PostgreSQL.Stores;
using FluentAssertions;
using Npgsql;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.SQL.PostgreSQL.Tests;

/// <summary>
/// TASK-1037 — TASK-1027's checks, for a plain <c>AbstractLogModel</c> marked <c>[UtcTimestamps]</c> (how the Users, Tagging,
/// Customers, Inventory, Pricing and Product models declare their audit times now) instead of the SQL log base. The
/// text below is TASK-1027's and holds for both: the marker maps the three columns exactly as <c>[UtcField]</c> does.
/// <para></para>
/// TASK-1027 — <c>AbstractDatabaseLogModel</c>'s <c>CreatedAt</c> / <c>UpdatedAt</c> / <c>PrevUpdatedAt</c> are
/// <c>[UtcField]</c>, against a real PostgreSQL. They were wall clocks, so every consumer's created and updated times read
/// back <c>Unspecified</c> (DraCode's stats shifted them by the machine's offset).
///
/// <para>
/// The case that matters is a table created <b>before</b> the change: its columns are still <c>timestamp</c> until the
/// consumer runs the type change. Measured before the fix: every read through the new mapping threw
/// <c>InvalidCastException</c>, and <c>PlanRepair</c> skipped the type change as lossy. Now the read takes a wall-clock
/// column as UTC, and the plan carries <c>ALTER … TYPE TIMESTAMPTZ USING col AT TIME ZONE 'UTC'</c>.
/// </para>
///
/// <para>
/// Not covered by design: a <b>write</b> before the ALTER on a server whose session time zone is not UTC binds a
/// <c>timestamptz</c> into a <c>timestamp</c> column, which PostgreSQL converts to the session's wall clock (measured:
/// 00:30Z stored as 01:30 in Europe/Bratislava). No binding serves both column types, so the ALTER runs first.
/// </para>
/// </summary>
public class Task1037LogModelLiveTests
{
    private const string TableName = "T1037Log";
    private static readonly DateTime At = new(2026, 10, 31, 0, 30, 0, DateTimeKind.Utc);

    [Table(TableName)]
    [UtcTimestamps] public class LogRow : AbstractLogModel { public string Label { get; set; } = ""; }

    /// <summary>The same table as the log model mapped it before TASK-1027.</summary>
    [Table(TableName)]
    public class WallLogRow : AbstractModel
    {
        public string Label { get; set; } = "";
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public DateTime? PrevUpdatedAt { get; set; }
    }

    private static string? Host => Environment.GetEnvironmentVariable("BIRKO_PG_HOST");
    private static int Port => int.TryParse(Environment.GetEnvironmentVariable("BIRKO_PG_PORT"), out var p) ? p : 5432;
    private static string User => Environment.GetEnvironmentVariable("BIRKO_PG_USER") ?? "postgres";
    private static string Password => Environment.GetEnvironmentVariable("BIRKO_PG_PASSWORD") ?? "postgres";
    private static bool RequireLive => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE"));
    private static PostgreSqlSettings Settings(string db) => new(Host!, db, User, Password) { Port = Port };

    private readonly ITestOutputHelper _output;
    public Task1037LogModelLiveTests(ITestOutputHelper output) => _output = output;

    private bool RequireServer()
    {
        if (!string.IsNullOrWhiteSpace(Host)) return true;
        const string message = "SKIPPED: no live PostgreSQL. Set BIRKO_PG_HOST to exercise this test; "
                             + "set BIRKO_REQUIRE_LIVE to make its absence a failure.";
        _output.WriteLine(message);
        if (RequireLive) throw new InvalidOperationException(message);
        return false;
    }

    private static string Scalar(string sql, string db)
    {
        using var c = new NpgsqlConnection(Settings(db).GetConnectionString());
        c.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        return cmd.ExecuteScalar()?.ToString() ?? "<null>";
    }

    private static string ColumnType(string column, string db)
        => Scalar("SELECT data_type FROM information_schema.columns "
                + $"WHERE table_name = '{TableName}' AND column_name = '{column.ToLowerInvariant()}'", db);

    /// <summary>A database of its own with the given session time zone, dropped afterwards.</summary>
    private static async Task InDatabase(string zone, Func<string, Task> body)
    {
        var admin = LiveDatabase.Name("PG");
        var db = LiveDatabase.RunName("PG", "birko_t1037_" + zone.Replace("/", "_").ToLowerInvariant());
        Scalar($"DROP DATABASE IF EXISTS {db} WITH (FORCE)", admin);
        Scalar($"CREATE DATABASE {db}", admin);
        Scalar($"ALTER DATABASE {db} SET TimeZone TO '{zone}'", admin);
        NpgsqlConnection.ClearAllPools();
        try { await body(db); }
        finally
        {
            NpgsqlConnection.ClearAllPools();
            try { Scalar($"DROP DATABASE IF EXISTS {db} WITH (FORCE)", admin); } catch { }
        }
    }

    private static AsyncPostgreSQLStore<T> Store<T>(string db) where T : AbstractModel
    {
        var store = new AsyncPostgreSQLStore<T>();
        store.SetSettings(Settings(db));
        return store;
    }

    [Fact]
    public async Task A_new_log_model_table_stores_instants_and_reads_them_back_as_utc()
    {
        if (!RequireServer()) return;
        await InDatabase("UTC", async db =>
        {
            var store = Store<LogRow>(db);
            await store.CreateAsync(new LogRow { Guid = Guid.NewGuid(), Label = "new", CreatedAt = At, UpdatedAt = At, PrevUpdatedAt = At.AddHours(-1) },
                null, CancellationToken.None);

            ColumnType("CreatedAt", db).Should().Be("timestamp with time zone");
            ColumnType("PrevUpdatedAt", db).Should().Be("timestamp with time zone");
            var read = (await store.ReadAsync()).Single();
            read.CreatedAt.Should().Be(At);
            read.CreatedAt.Kind.Should().Be(DateTimeKind.Utc, "the whole point: a consumer's ToUniversalTime() must be a no-op");
            read.UpdatedAt.Kind.Should().Be(DateTimeKind.Utc);
            read.PrevUpdatedAt.Should().Be(At.AddHours(-1));
            read.PrevUpdatedAt!.Value.Kind.Should().Be(DateTimeKind.Utc);
        });
    }

    [Theory]
    [InlineData("UTC")]
    [InlineData("Europe/Bratislava")]
    public async Task A_table_created_before_the_change_reads_as_utc_and_is_repaired_by_the_plan(string zone)
    {
        if (!RequireServer()) return;
        await InDatabase(zone, async db =>
        {
            // A row written while the log model was a wall clock.
            await Store<WallLogRow>(db).CreateAsync(new WallLogRow { Guid = Guid.NewGuid(), Label = "old", CreatedAt = At, UpdatedAt = At },
                null, CancellationToken.None);
            ColumnType("CreatedAt", db).Should().Be("timestamp without time zone");

            // Before the ALTER: readable, as UTC (threw InvalidCastException before the fix).
            var store = Store<LogRow>(db);
            var before = (await store.ReadAsync()).Single();
            before.CreatedAt.Should().Be(At, "a wall-clock column of the log model held UtcNow, so it is read as UTC");
            before.CreatedAt.Kind.Should().Be(DateTimeKind.Utc);
            before.PrevUpdatedAt.Should().BeNull();

            // The plan carries the type change (it was skipped as lossy before the fix).
            var connector = new PostgreSQLConnector(Settings(db));
            var plan = connector.PlanRepair(typeof(LogRow));
            foreach (var s in plan.Statements) _output.WriteLine(s);
            plan.Statements.Should().HaveCount(3);
            plan.Statements.Should().OnlyContain(s => s.Contains("TYPE TIMESTAMPTZ USING") && s.EndsWith("AT TIME ZONE 'UTC'"));
            foreach (var s in plan.Statements) Scalar(s, db);
            NpgsqlConnection.ClearAllPools();

            connector.DetectDrift(typeof(LogRow)).Drifts.Should().BeEmpty();
            ColumnType("CreatedAt", db).Should().Be("timestamp with time zone");
            var after = (await store.ReadAsync()).Single();
            after.CreatedAt.Should().Be(At, $"USING … AT TIME ZONE 'UTC' keeps the instant whatever the session zone ({zone})");
            (await store.ReadAsync(x => x.CreatedAt >= At && x.CreatedAt <= At.AddMinutes(1), null, null, null)).Should().HaveCount(1);
        });
    }
}
