using System;
using System.Collections.Generic;
using System.Linq;
using Birko.Data.Models;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.TimescaleDB.Stores;
using Birko.Data.Stores;
using Birko.Models.SQL.Mapping;
using FluentAssertions;
using Npgsql;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.TimescaleDB.Tests;

/// <summary>
/// TASK-1147, live: an aggregate's time bucket over a UTC column (<c>IsUtc</c> / <c>[UtcField]</c>) is read as the column
/// is read, so it comes back as a UTC instant, as the in-memory aggregation (<c>AggregateHelper</c>) gives it.
/// <para>Gated on <c>BIRKO_TS_HOST</c>; <c>BIRKO_REQUIRE_LIVE</c> makes its absence a failure.</para>
/// </summary>
public class Task1147TimeBucketUtcKindLiveTests(ITestOutputHelper output) : IDisposable
{
    private const string TableName = "TsAgg1147Rows";

    private static string? Host => Environment.GetEnvironmentVariable("BIRKO_TS_HOST");
    private static int Port => int.TryParse(Environment.GetEnvironmentVariable("BIRKO_TS_PORT"), out var p) ? p : 5432;
    private static string User => Environment.GetEnvironmentVariable("BIRKO_TS_USER") ?? "postgres";
    private static string Password => Environment.GetEnvironmentVariable("BIRKO_TS_PASSWORD") ?? "postgres";
    private static string Database => LiveDatabase.Name("TS");

    private bool RequireServer()
    {
        if (!string.IsNullOrWhiteSpace(Host)) return true;
        const string message = "SKIPPED: no live TimescaleDB. Set BIRKO_TS_HOST; set BIRKO_REQUIRE_LIVE to make its absence a failure.";
        output.WriteLine(message);
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE"))) throw new InvalidOperationException(message);
        return false;
    }

    private static TimescaleDBSettings Settings() => new(Host!, Database, User, Password, Port, "At", "1 day");

    public class UtcRow : AbstractModel
    {
        public int Amount { get; set; }
        public DateTime At { get; set; }
    }

    private sealed class UtcRowMapping : IModelMapping<UtcRow>
    {
        public void Configure(ModelMap<UtcRow> map)
        {
            map.ToTable(TableName).HasPrimary(x => x.At);
            map.Property(x => x.Amount);
            map.Property(x => x.At).IsUtc();
        }
    }

    static Task1147TimeBucketUtcKindLiveTests()
    {
        var registry = new ModelMapRegistry();
        registry.Register(new UtcRowMapping());
        registry.ApplyToDatabase();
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
    public void A_bucket_over_a_UTC_column_is_a_UTC_instant_as_in_memory()
    {
        if (!RequireServer()) return;
        Exec($"DROP TABLE IF EXISTS \"{TableName}\" CASCADE");
        new TimescaleDBConnector(Settings()).CreateTable(new[] { typeof(UtcRow) });
        var store = new TimescaleDBStore<UtcRow>();
        store.SetSettings(Settings());
        var at = new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);
        var rows = new List<UtcRow>
        {
            new() { Guid = Guid.NewGuid(), Amount = 1, At = at.AddMinutes(5) },
            new() { Guid = Guid.NewGuid(), Amount = 4, At = at.AddMinutes(70) },
        };
        store.Create(rows);
        var query = new AggregateQuery<UtcRow>
        {
            TimeColumn = "At",
            TimeBucketInterval = "1 hour",
            Aggregates = new[] { new AggregateField(AggregateFunction.Sum, "Amount", "total") },
            OrderBy = new Dictionary<string, bool> { ["bucket_time"] = false },
        };

        var server = store.Aggregate(query).Select(r => r.GetBucketTime()!.Value).ToList();
        var memory = AggregateHelper.LinqAggregate(rows, query).Select(r => r.GetBucketTime()!.Value).ToList();

        output.WriteLine("server: " + string.Join(", ", server.Select(b => b.ToString("o") + " " + b.Kind)));
        output.WriteLine("memory: " + string.Join(", ", memory.Select(b => b.ToString("o") + " " + b.Kind)));
        server.Select(b => b.Kind).Should().AllBeEquivalentTo(DateTimeKind.Utc);
        server.Should().Equal(memory);
    }
}
