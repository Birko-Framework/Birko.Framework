using System;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.TimescaleDB.Stores;
using FluentAssertions;
using Npgsql;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.TimescaleDB.Tests;

/// <summary>
/// TASK-304, live TimescaleDB: a (Guid, Ts) telemetry entity deriving from the framework's <c>AbstractDatabaseModel</c>
/// keeps many readings per Guid; the composite key (Ts, Guid) is what is unique. Gated on <c>BIRKO_TS_HOST</c>.
/// </summary>
public class Task304BaseModelCompositeKeyLiveTests(ITestOutputHelper output) : IDisposable
{
    private const string TableName = "T304TsReadings";

    private static string? Host => Environment.GetEnvironmentVariable("BIRKO_TS_HOST");
    private static int Port => int.TryParse(Environment.GetEnvironmentVariable("BIRKO_TS_PORT"), out var p) ? p : 5432;
    private static TimescaleDBSettings Settings() => new(Host!, LiveDatabase.Name("TS"),
        Environment.GetEnvironmentVariable("BIRKO_TS_USER") ?? "postgres", Environment.GetEnvironmentVariable("BIRKO_TS_PASSWORD") ?? "postgres",
        Port, "Ts", "1 day");

    [Table(TableName)]
    public class Reading : Birko.Data.Models.AbstractDatabaseModel
    {
        [PrimaryField] public DateTime Ts { get; set; }
        public int Value { get; set; }
    }

    private static void Exec(string sql)
    {
        using var conn = new NpgsqlConnection(Settings().GetConnectionString());
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    public void Dispose()
    {
        if (string.IsNullOrWhiteSpace(Host)) return;
        try { Exec($"DROP TABLE IF EXISTS \"{TableName}\" CASCADE"); } catch { }
    }

    [Fact]
    public void Readings_share_a_Guid_and_the_composite_key_stays_unique()
    {
        if (string.IsNullOrWhiteSpace(Host))
        {
            const string message = "SKIPPED: no live TimescaleDB. Set BIRKO_TS_HOST; set BIRKO_REQUIRE_LIVE to make its absence a failure.";
            output.WriteLine(message);
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE"))) throw new InvalidOperationException(message);
            return;
        }
        Exec($"DROP TABLE IF EXISTS \"{TableName}\" CASCADE");
        var connector = new TimescaleDBConnector(Settings());
        connector.CreateTable(new[] { typeof(Reading) });
        var guid = Guid.NewGuid();
        var t0 = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        connector.Insert(typeof(Reading), new Reading { Guid = guid, Ts = t0, Value = 1 });
        connector.Invoking(c => c.Insert(typeof(Reading), new Reading { Guid = guid, Ts = t0.AddMinutes(1), Value = 2 })).Should().NotThrow();
        connector.Invoking(c => c.Insert(typeof(Reading), new Reading { Guid = guid, Ts = t0, Value = 3 })).Should().Throw<Exception>();
    }
}
