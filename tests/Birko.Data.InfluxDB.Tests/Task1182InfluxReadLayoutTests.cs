using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Birko.Data.InfluxDB.Attributes;
using Birko.Data.InfluxDB.Stores;
using Birko.Data.Models;
using Birko.Data.Stores;
using FluentAssertions;
using InfluxDB.Client;
using InfluxDB.Client.Api.Domain;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.InfluxDB.Tests;

/// <summary>
/// TASK-1182 (EPIC-026): an opted-in model is read, counted and aggregated over the whole range InfluxDB stores, so a point in
/// the future or before 1970 is found; a read by id filters the id FIELD after the pivot. The original layout's queries are
/// unchanged (pinned). An enum, written as its name, is read back by name in both layouts: it read back as its default.
/// </summary>
public class Task1182InfluxReadLayoutTests
{
    private readonly ITestOutputHelper _output;
    public Task1182InfluxReadLayoutTests(ITestOutputHelper output) => _output = output;

    public enum Level { Low, High }

    public class Plain : AbstractModel
    {
        public string? Name { get; set; }
        public Level Level { get; set; }
    }

    public class Reading : AbstractModel
    {
        [InfluxTimestamp] public DateTime At { get; set; }
        [InfluxTag] public string? Sensor { get; set; }
        [InfluxTag] public Level Level { get; set; }
        public double Value { get; set; }
    }

    public class OffsetReading : AbstractModel
    {
        [InfluxTimestamp] public DateTimeOffset At { get; set; }
        [InfluxTag] public bool Calibrated { get; set; }
        public int Value { get; set; }
    }

    private static readonly Guid Id = Guid.Parse("11111111-2222-3333-4444-555555555555");

    /// <summary>
    /// The original layout's read queries, pinned: the count and the bulk read as they were before TASK-1182 (9d0ac2de); the
    /// read by id and the single read as TASK-1187 corrected them (their <c>last()</c> after a pivot was refused by the server).
    /// </summary>
    [Fact]
    public void The_original_layout_reads_with_the_same_queries()
    {
        InfluxReadPlan.ReadById<Plain>("b", "Plain", Id).Should().Be(
            "from(bucket: \"b\") |> range(start: 0) |> filter(fn: (r) => r._measurement == \"Plain\") "
            + "|> filter(fn: (r) => r.Guid == \"11111111-2222-3333-4444-555555555555\") "
            + "|> pivot(rowKey: [\"_time\"], columnKey: [\"_field\"], valueColumn: \"_value\") |> last(column: \"_time\")");
        InfluxReadPlan.ReadFirst<Plain>("b", "Plain").Should().Be(InfluxReadPlan.Flux<Plain>("b", "Plain", null, null, null, null));
        InfluxReadPlan.Count<Plain>("b", "Plain").Should().Be(
            "from(bucket: \"b\") |> range(start: 0) |> filter(fn: (r) => r._measurement == \"Plain\") "
            + "|> pivot(rowKey: [\"_time\"], columnKey: [\"_field\"], valueColumn: \"_value\") |> group() "
            + "|> distinct(column: \"Guid\") |> count()");
        InfluxReadPlan.Flux<Plain>("b", "Plain", null, null, null, null).Should().Be(
            "from(bucket: \"b\") |> range(start: 0) |> filter(fn: (r) => r._measurement == \"Plain\") "
            + "|> pivot(rowKey: [\"_time\"], columnKey: [\"_field\"], valueColumn: \"_value\") |> group() "
            + "|> sort(columns: [\"_time\"], desc: true) |> unique(column: \"Guid\")");
    }

    [Fact]
    public void A_declared_model_reads_the_whole_range_and_filters_the_id_field_after_the_pivot()
    {
        var byId = InfluxReadPlan.ReadById<Reading>("b", "Reading", Id);

        byId.Should().Contain(InfluxReadPlan.WholeRange);
        byId.IndexOf("r.Guid ==", StringComparison.Ordinal).Should().BeGreaterThan(byId.IndexOf("pivot(", StringComparison.Ordinal));
        InfluxReadPlan.Count<Reading>("b", "Reading").Should().Contain(InfluxReadPlan.WholeRange);
        InfluxReadPlan.Flux<Reading>("b", "Reading", null, null, null, null).Should().Contain(InfluxReadPlan.WholeRange);
    }

    // ── live ──

    private static readonly DateTime Past = new(1950, 6, 1, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Now = new(2026, 3, 4, 5, 6, 7, DateTimeKind.Utc);
    private static readonly DateTime Future = new(2100, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static Reading[] Seed() => new[]
    {
        new Reading { At = Past, Sensor = "s1", Level = Level.High, Value = 1.5 },
        new Reading { At = Now, Sensor = "s2", Level = Level.Low, Value = 2.5 },
        new Reading { At = Future, Sensor = "s2", Level = Level.High, Value = 4.0 },
    };

    [Fact]
    public async Task Live_the_sync_store_reads_counts_and_aggregates_every_point_past_and_future()
    {
        await WithBucket(async (url, bucket, token) =>
        {
            using var store = new InfluxDBStore<Reading>();
            store.SetSettings(new Settings(url, bucket, token, Org));
            var seed = Seed();
            store.Create(seed);

            var all = store.Read().OrderBy(r => r.At).ToList();
            all.Should().BeEquivalentTo(seed.OrderBy(r => r.At), o => o.WithStrictOrdering());
            all.Select(r => r.At.Kind).Should().AllBeEquivalentTo(DateTimeKind.Utc);

            store.Read(seed[0].Guid!.Value).Should().BeEquivalentTo(seed[0]);
            store.Read(seed[2].Guid!.Value).Should().BeEquivalentTo(seed[2]);
            store.Read(Guid.NewGuid()).Should().BeNull();
            store.Read(x => x.Sensor == "s2", null, null, null).Select(r => r.Guid).Should().BeEquivalentTo(new[] { seed[1].Guid, seed[2].Guid });
            store.ReadFirst(x => x.Level == Level.High && x.At < Now).Should().BeEquivalentTo(seed[0]);
            store.Count().Should().Be(3);
            store.Count(x => x.Level == Level.High).Should().Be(2);

            var sums = store.Aggregate(new AggregateQuery<Reading>
            {
                GroupByFields = new[] { nameof(Reading.Sensor) },
                Aggregates = new[] { new AggregateField(AggregateFunction.Sum, nameof(Reading.Value), "v") },
            });
            sums.ToDictionary(r => (string)r.Values[nameof(Reading.Sensor)]!, r => Convert.ToDouble(r.Values["v"]))
                .Should().BeEquivalentTo(new Dictionary<string, double> { ["s1"] = 1.5, ["s2"] = 6.5 });
        });
    }

    [Fact]
    public async Task Live_the_async_store_reads_counts_and_aggregates_every_point_past_and_future()
    {
        await WithBucket(async (url, bucket, token) =>
        {
            using var store = new AsyncInfluxDBStore<Reading>();
            store.SetSettings(new Settings(url, bucket, token, Org));
            var seed = Seed();
            await store.CreateAsync(seed);

            (await store.ReadAsync()).OrderBy(r => r.At).Should().BeEquivalentTo(seed.OrderBy(r => r.At), o => o.WithStrictOrdering());
            (await store.ReadAsync(seed[0].Guid!.Value)).Should().BeEquivalentTo(seed[0]);
            (await store.ReadAsync(seed[2].Guid!.Value)).Should().BeEquivalentTo(seed[2]);
            (await store.ReadAsync(x => x.Sensor == "s2", null, null, null)).Should().HaveCount(2);
            (await store.ReadFirstAsync(x => x.At > Now)).Should().BeEquivalentTo(seed[2]);
            (await store.CountAsync()).Should().Be(3);
            (await store.CountAsync(x => x.Sensor == "s1")).Should().Be(1);

            var count = await store.AggregateAsync(new AggregateQuery<Reading>
            {
                Aggregates = new[] { new AggregateField(AggregateFunction.Count, nameof(Reading.Value), "n") },
            });
            Convert.ToInt64(count.Single().Values["n"]).Should().Be(3);
        });
    }

    [Fact]
    public async Task Live_a_DateTimeOffset_timestamp_and_a_bool_tag_read_back()
    {
        await WithBucket(async (url, bucket, token) =>
        {
            using var store = new AsyncInfluxDBStore<OffsetReading>();
            store.SetSettings(new Settings(url, bucket, token, Org));
            var written = new OffsetReading { At = new DateTimeOffset(1960, 2, 3, 4, 5, 6, TimeSpan.FromHours(2)), Calibrated = true, Value = 7 };
            await store.CreateAsync(written);

            var read = (await store.ReadAsync(written.Guid!.Value))!;
            read.At.Should().Be(written.At);
            read.Calibrated.Should().BeTrue();
            read.Value.Should().Be(7);
        });
    }

    /// <summary>The enum defect in the original layout: a field written as "High" read back as Low (the default).</summary>
    [Fact]
    public async Task Live_an_enum_reads_back_in_the_original_layout()
    {
        await WithBucket(async (url, bucket, token) =>
        {
            using var store = new InfluxDBStore<Plain>();
            store.SetSettings(new Settings(url, bucket, token, Org));
            var written = new Plain { Name = "p", Level = Level.High };
            store.Create(written);

            store.Read().Single().Level.Should().Be(Level.High);   // the bulk read: a read by id fails here on its own (TASK-1187)
        });
    }

    private const string Org = "birko";

    private async Task WithBucket(Func<string, string, string, Task> body)
    {
        var host = Environment.GetEnvironmentVariable("BIRKO_INFLUX_HOST");
        if (string.IsNullOrWhiteSpace(host))
        {
            const string message = "SKIPPED: no live InfluxDB. Set BIRKO_INFLUX_HOST; set BIRKO_REQUIRE_LIVE to make its absence a failure.";
            _output.WriteLine(message);
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE"))) throw new InvalidOperationException(message);
            return;
        }
        var port = int.TryParse(Environment.GetEnvironmentVariable("BIRKO_INFLUX_PORT"), out var p) ? p : 8086;
        var url = $"http://{host}:{port}";
        var user = Environment.GetEnvironmentVariable("BIRKO_INFLUX_USER") ?? "birko";
        var password = Environment.GetEnvironmentVariable("BIRKO_INFLUX_PASSWORD") ?? "birkopassword";

        using var admin = new global::InfluxDB.Client.InfluxDBClient(new InfluxDBClientOptions(url) { Username = user, Password = password });
        var org = (await admin.GetOrganizationsApi().FindOrganizationsAsync(org: Org)).First();
        var bucket = await admin.GetBucketsApi().CreateBucketAsync("birko_task1182_" + Guid.NewGuid().ToString("N"), org.Id);
        var resource = new PermissionResource(type: PermissionResource.TypeBuckets, id: bucket.Id, orgID: org.Id);
        var token = await admin.GetAuthorizationsApi().CreateAuthorizationAsync(org.Id, new List<Permission>
        {
            new(Permission.ActionEnum.Read, resource),
            new(Permission.ActionEnum.Write, resource),
        });
        try
        {
            await body(url, bucket.Name, token.Token);
        }
        finally
        {
            try { await admin.GetAuthorizationsApi().DeleteAuthorizationAsync(token); } catch { }
            try { await admin.GetBucketsApi().DeleteBucketAsync(bucket); } catch { }
        }
    }
}
