using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.MySQL.Stores;
using FluentAssertions;
using MySqlConnector;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.SQL.MySQL.Tests;

/// <summary>
/// TASK-1037 — TASK-1027's checks, for a plain <c>AbstractLogModel</c> marked <c>[UtcTimestamps]</c> (how the Users, Tagging,
/// Customers, Inventory, Pricing and Product models declare their audit times now) instead of the SQL log base. The
/// text below is TASK-1027's and holds for both: the marker maps the three columns exactly as <c>[UtcField]</c> does.
/// <para></para>
/// TASK-1027 — the log model's timestamps are <c>[UtcField]</c>, against a real MySQL (see the PostgreSQL twin). Here the
/// column type does not change (<c>[UtcField]</c> falls back to <c>DATETIME</c>, TASK-263), so a table created before
/// the change has no drift and reads as UTC at once (measured).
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

    private static string? Host => Environment.GetEnvironmentVariable("BIRKO_MYSQL_HOST");
    private static int Port => int.TryParse(Environment.GetEnvironmentVariable("BIRKO_MYSQL_PORT"), out var p) ? p : 3306;
    private static string User => Environment.GetEnvironmentVariable("BIRKO_MYSQL_USER") ?? "root";
    private static string Password => Environment.GetEnvironmentVariable("BIRKO_MYSQL_PASSWORD") ?? "root";
    private static bool RequireLive => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE"));
    private static MySqlSettings Settings() => new(Host!, LiveDatabase.Dedicated("MYSQL", "task1037logmodel"), User, Password, Port);

    private readonly ITestOutputHelper _output;
    public Task1037LogModelLiveTests(ITestOutputHelper output) => _output = output;

    private bool RequireServer()
    {
        if (!string.IsNullOrWhiteSpace(Host)) return true;
        const string message = "SKIPPED: no live MySQL. Set BIRKO_MYSQL_HOST to exercise this test; "
                             + "set BIRKO_REQUIRE_LIVE to make its absence a failure.";
        _output.WriteLine(message);
        if (RequireLive) throw new InvalidOperationException(message);
        return false;
    }

    private static void Drop()
    {
        using var c = new MySqlConnection(Settings().GetConnectionString());
        c.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = $"DROP TABLE IF EXISTS `{TableName}`";
        cmd.ExecuteNonQuery();
    }

    private static AsyncMySQLStore<T> Store<T>() where T : AbstractModel
    {
        var store = new AsyncMySQLStore<T>();
        store.SetSettings(Settings());
        return store;
    }

    public void Dispose()
    {
        if (string.IsNullOrWhiteSpace(Host)) return;
        try { Drop(); } catch { }
    }

    [Fact]
    public async Task Log_model_timestamps_read_back_as_utc_in_a_new_table_and_in_one_created_before_the_change()
    {
        if (!RequireServer()) return;
        Drop();
        await Store<WallLogRow>().CreateAsync(new WallLogRow { Guid = Guid.NewGuid(), Label = "old", CreatedAt = At, UpdatedAt = At },
            null, CancellationToken.None);
        var store = Store<LogRow>();
        await store.CreateAsync(new LogRow { Guid = Guid.NewGuid(), Label = "new", CreatedAt = At, UpdatedAt = At, PrevUpdatedAt = At.AddHours(-1) },
            null, CancellationToken.None);

        var rows = (await store.ReadAsync()).ToDictionary(r => r.Label);
        foreach (var label in new[] { "old", "new" })
        {
            rows[label].CreatedAt.Should().Be(At, label);
            rows[label].CreatedAt.Kind.Should().Be(DateTimeKind.Utc, label);
        }
        rows["new"].PrevUpdatedAt.Should().Be(At.AddHours(-1));
        rows["old"].PrevUpdatedAt.Should().BeNull();
        (await store.ReadAsync(x => x.CreatedAt >= At && x.CreatedAt <= At.AddMinutes(1), null, null, null)).Should().HaveCount(2);
        new Birko.Data.SQL.Connectors.MySQLConnector(Settings()).DetectDrift(typeof(LogRow)).Drifts.Should().BeEmpty(
            "[UtcField] declares DATETIME on MySQL, as the wall clock did");
    }
}
