using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.MSSql.Stores;
using FluentAssertions;
using Microsoft.Data.SqlClient;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.SQL.MSSql.Tests;

/// <summary>
/// TASK-1037 — TASK-1027's checks, for a plain <c>AbstractLogModel</c> marked <c>[UtcTimestamps]</c> (how the Users, Tagging,
/// Customers, Inventory, Pricing and Product models declare their audit times now) instead of the SQL log base. The
/// text below is TASK-1027's and holds for both: the marker maps the three columns exactly as <c>[UtcField]</c> does.
/// <para></para>
/// TASK-1027 — the log model's timestamps are <c>[UtcField]</c>, against a real SQL Server (see the PostgreSQL twin).
/// Measured before the fix: a table created while they were wall clocks (<c>datetime2</c>) threw
/// <c>InvalidCastException</c> on every read through the new mapping, and <c>PlanRepair</c> skipped the type change. A
/// write before the ALTER was already right here: SQL Server drops a +00:00 offset converting to <c>datetime2</c>.
/// </summary>
public class Task1037LogModelLiveTests : IDisposable
{
    private const string TableName = "T1037Log";
    private static readonly DateTime At = new(2026, 10, 31, 0, 30, 0, DateTimeKind.Utc);

    [Table(TableName)]
    [UtcTimestamps] public class LogRow : AbstractLogModel { public string Label { get; set; } = ""; }

    [Table(TableName)]
    public class WallLogRow : AbstractModel
    {
        public string Label { get; set; } = "";
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public DateTime? PrevUpdatedAt { get; set; }
    }

    private static string? Host => Environment.GetEnvironmentVariable("BIRKO_MSSQL_HOST");
    private static int Port => int.TryParse(Environment.GetEnvironmentVariable("BIRKO_MSSQL_PORT"), out var p) ? p : 1433;
    private static string User => Environment.GetEnvironmentVariable("BIRKO_MSSQL_USER") ?? "sa";
    private static string Password => Environment.GetEnvironmentVariable("BIRKO_MSSQL_PASSWORD") ?? "Birko!Passw0rd";
    private static bool RequireLive => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE"));
    private static MSSqlSettings Settings() => new(Host!, LiveDatabase.Dedicated("MSSQL", "task1037logmodel"), User, Password, Port) { TrustServerCertificate = true };

    private readonly ITestOutputHelper _output;
    public Task1037LogModelLiveTests(ITestOutputHelper output) => _output = output;

    private bool RequireServer()
    {
        if (!string.IsNullOrWhiteSpace(Host)) return true;
        const string message = "SKIPPED: no live SQL Server. Set BIRKO_MSSQL_HOST to exercise this test; "
                             + "set BIRKO_REQUIRE_LIVE to make its absence a failure.";
        _output.WriteLine(message);
        if (RequireLive) throw new InvalidOperationException(message);
        return false;
    }

    private static string Scalar(string sql)
    {
        using var c = new SqlConnection(Settings().GetConnectionString());
        c.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        return cmd.ExecuteScalar()?.ToString() ?? "<null>";
    }

    private static void Drop() => Scalar($"IF OBJECT_ID('{TableName}', 'U') IS NOT NULL DROP TABLE [{TableName}]");
    private static string ColumnType(string column)
        => Scalar($"SELECT DATA_TYPE FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME='{TableName}' AND COLUMN_NAME='{column}'");

    private static AsyncMSSqlStore<T> Store<T>() where T : AbstractModel
    {
        var store = new AsyncMSSqlStore<T>();
        store.SetSettings(Settings());
        return store;
    }

    public void Dispose()
    {
        if (string.IsNullOrWhiteSpace(Host)) return;
        try { Drop(); } catch { }
    }

    [Fact]
    public async Task A_new_log_model_table_stores_instants_and_reads_them_back_as_utc()
    {
        if (!RequireServer()) return;
        Drop();
        var store = Store<LogRow>();
        await store.CreateAsync(new LogRow { Guid = Guid.NewGuid(), Label = "new", CreatedAt = At, UpdatedAt = At, PrevUpdatedAt = At.AddHours(-1) },
            null, CancellationToken.None);

        ColumnType("CreatedAt").Should().Be("datetimeoffset");
        var read = (await store.ReadAsync()).Single();
        read.CreatedAt.Should().Be(At);
        read.CreatedAt.Kind.Should().Be(DateTimeKind.Utc);
        read.PrevUpdatedAt.Should().Be(At.AddHours(-1));
        read.PrevUpdatedAt!.Value.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Fact]
    public async Task A_table_created_before_the_change_reads_as_utc_and_is_repaired_by_the_plan()
    {
        if (!RequireServer()) return;
        Drop();
        await Store<WallLogRow>().CreateAsync(new WallLogRow { Guid = Guid.NewGuid(), Label = "old", CreatedAt = At, UpdatedAt = At },
            null, CancellationToken.None);
        ColumnType("CreatedAt").Should().Be("datetime2");

        var store = Store<LogRow>();
        var before = (await store.ReadAsync()).Single();
        before.CreatedAt.Should().Be(At);
        before.CreatedAt.Kind.Should().Be(DateTimeKind.Utc);
        before.PrevUpdatedAt.Should().BeNull();

        var connector = new MSSqlConnector(Settings());
        var plan = connector.PlanRepair(typeof(LogRow));
        foreach (var s in plan.Statements) _output.WriteLine(s);
        plan.Statements.Should().HaveCount(3);
        plan.Statements.Should().OnlyContain(s => s.Contains(" DATETIMEOFFSET"));
        plan.Statements.Should().Contain(s => s.Contains("PrevUpdatedAt") && s.EndsWith(" NULL") && !s.EndsWith("NOT NULL"),
            "ALTER COLUMN restates nullability, and PrevUpdatedAt is nullable");
        foreach (var s in plan.Statements) Scalar(s);

        connector.DetectDrift(typeof(LogRow)).Drifts.Should().BeEmpty();
        var after = (await store.ReadAsync()).Single();
        after.CreatedAt.Should().Be(At, "SQL Server gives each value offset +00:00, the instant the field read");
        (await store.ReadAsync(x => x.CreatedAt >= At && x.CreatedAt <= At.AddMinutes(1), null, null, null)).Should().HaveCount(1);
    }
}
