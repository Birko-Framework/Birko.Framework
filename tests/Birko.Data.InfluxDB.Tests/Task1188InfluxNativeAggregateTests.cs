using System;
using System.Collections.Generic;
using System.Globalization;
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
/// TASK-1188 (EPIC-026): native Flux aggregation for the opt-in layout, only for the queries proven to answer as the in-memory
/// aggregate does. Each live case runs the store's aggregate (native) and <see cref="AggregateHelper.LinqAggregate{T}"/> over
/// the store's own rows, and compares every row's values with their types.
/// </summary>
public class Task1188InfluxNativeAggregateTests
{
    private readonly ITestOutputHelper _output;
    public Task1188InfluxNativeAggregateTests(ITestOutputHelper output) => _output = output;

    public enum Level { Low, High }

    public class Reading : AbstractModel
    {
        [InfluxTimestamp] public DateTime At { get; set; }
        [InfluxTag] public string? Sensor { get; set; }
        [InfluxTag] public Level Level { get; set; }
        [InfluxTag] public bool Calibrated { get; set; }
        public int Count { get; set; }
        public long Total { get; set; }
        public double Value { get; set; }
        public int? Maybe { get; set; }
    }

    public class Plain : AbstractModel { public string? Sensor { get; set; } public int Count { get; set; } }

    private static AggregateQuery<Reading> Q(string[] groupBy, params (AggregateFunction F, string P)[] aggregates) => new()
    {
        GroupByFields = groupBy,
        Aggregates = aggregates.Select((a, i) => new AggregateField(a.F, a.P, $"a{i}")).ToArray(),
    };

    private static readonly string[] None = Array.Empty<string>();
    private static readonly string[] BySensor = { nameof(Reading.Sensor) };
    private static readonly string[] BySensorLevel = { nameof(Reading.Sensor), nameof(Reading.Level) };
    private static readonly string[] ByCalibrated = { nameof(Reading.Calibrated) };

    public static IEnumerable<object[]> NativeQueries()
    {
        yield return new object[] { "count, ungrouped", Q(None, (AggregateFunction.Count, nameof(Reading.Count))) };
        yield return new object[] { "count by sensor (one left off)", Q(BySensor, (AggregateFunction.Count, nameof(Reading.Count))) };
        yield return new object[] { "sum int and long by sensor and level", Q(BySensorLevel, (AggregateFunction.Sum, nameof(Reading.Count)), (AggregateFunction.Sum, nameof(Reading.Total))) };
        yield return new object[] { "avg int and long by level", Q(new[] { nameof(Reading.Level) }, (AggregateFunction.Avg, nameof(Reading.Count)), (AggregateFunction.Avg, nameof(Reading.Total))) };
        yield return new object[] { "min and max of int, long, double by bool tag", Q(ByCalibrated,
            (AggregateFunction.Min, nameof(Reading.Count)), (AggregateFunction.Max, nameof(Reading.Total)),
            (AggregateFunction.Min, nameof(Reading.Value)), (AggregateFunction.Max, nameof(Reading.Value))) };
        yield return new object[] { "a nullable int with nulls", Q(BySensor,
            (AggregateFunction.Sum, nameof(Reading.Maybe)), (AggregateFunction.Avg, nameof(Reading.Maybe)),
            (AggregateFunction.Min, nameof(Reading.Maybe)), (AggregateFunction.Max, nameof(Reading.Maybe)), (AggregateFunction.Count, nameof(Reading.Maybe))) };
    }

    [Fact]
    public void Only_the_queries_proven_exact_are_planned_natively()
    {
        foreach (var row in NativeQueries())
            InfluxNativeAggregate.Plan("b", "Reading", (AggregateQuery<Reading>)row[1]).Should().NotBeNull((string)row[0]);

        var inMemory = new (string Why, AggregateQuery<Reading> Query)[]
        {
            ("a double sum", Q(None, (AggregateFunction.Sum, nameof(Reading.Value)))),
            ("a double avg", Q(None, (AggregateFunction.Avg, nameof(Reading.Value)))),
            ("a filter", new() { Filter = x => x.Count > 1, Aggregates = new[] { new AggregateField(AggregateFunction.Count, "Count") } }),
            ("an ordering", new() { GroupByFields = BySensor, OrderBy = new Dictionary<string, bool> { ["Sensor"] = false }, Aggregates = new[] { new AggregateField(AggregateFunction.Count, "Count") } }),
            ("a limit", new() { Limit = 1, Aggregates = new[] { new AggregateField(AggregateFunction.Count, "Count") } }),
            ("a group by a field", Q(new[] { nameof(Reading.Count) }, (AggregateFunction.Count, nameof(Reading.Count)))),
            ("a time bucket", new() { TimeBucketInterval = "1 hour", TimeColumn = "At", Aggregates = new[] { new AggregateField(AggregateFunction.Count, "Count") } }),
        };
        foreach (var (why, query) in inMemory) InfluxNativeAggregate.Plan("b", "Reading", query).Should().BeNull(why);

        InfluxNativeAggregate.Plan("b", "Plain", new AggregateQuery<Plain> { Aggregates = new[] { new AggregateField(AggregateFunction.Count, "Count") } })
            .Should().BeNull("the original layout aggregates in memory");
    }

    private static Reading[] Seed()
    {
        var t = new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc);
        var rnd = new Random(11);
        return Enumerable.Range(0, 60).Select(k => new Reading
        {
            At = t.AddSeconds(k),
            Sensor = k % 4 == 3 ? null : "s" + (k % 3),
            Level = k % 2 == 0 ? Level.Low : Level.High,
            Calibrated = k % 5 == 0,
            Count = rnd.Next(-50, 50),
            Total = rnd.Next() * 1000L,
            Value = rnd.NextDouble() * 100 - 20,
            Maybe = k % 3 == 0 ? null : rnd.Next(0, 9),
        }).ToArray();
    }

    private static List<string> Render(IEnumerable<AggregateResult> rows)
        => rows.Select(r => string.Join(" | ", r.Values.OrderBy(v => v.Key, StringComparer.Ordinal)
                .Select(v => $"{v.Key}={(v.Value == null ? "null" : Convert.ToString(v.Value, CultureInfo.InvariantCulture) + ":" + v.Value.GetType().Name)}")))
            .OrderBy(s => s, StringComparer.Ordinal).ToList();

    [Theory]
    [MemberData(nameof(NativeQueries))]
    public async Task Live_the_async_store_answers_natively_as_in_memory(string name, AggregateQuery<Reading> query)
    {
        await WithBucket(async (url, bucket, token) =>
        {
            using var store = new AsyncInfluxDBStore<Reading>();
            store.SetSettings(new Settings(url, bucket, token, Org));
            await store.CreateAsync(Seed());

            var expected = Render(AggregateHelper.LinqAggregate(await store.ReadAsync(), query));
            var actual = Render(await store.AggregateAsync(query));

            actual.Should().Equal(expected, name);
        });
    }

    [Fact]
    public async Task Live_the_sync_store_answers_natively_as_in_memory()
    {
        await WithBucket((url, bucket, token) =>
        {
            using var store = new InfluxDBStore<Reading>();
            store.SetSettings(new Settings(url, bucket, token, Org));
            store.Create(Seed());
            foreach (var row in NativeQueries())
            {
                var query = (AggregateQuery<Reading>)row[1];
                Render(store.Aggregate(query)).Should().Equal(Render(AggregateHelper.LinqAggregate(store.Read(), query)), (string)row[0]);
            }
            return Task.CompletedTask;
        });
    }

    /// <summary>TASK-886: an ungrouped query over no rows answers one row, Count 0 and Sum 0 in its type, the others null.</summary>
    [Fact]
    public async Task Live_an_ungrouped_query_over_no_rows_answers_one_row()
    {
        await WithBucket(async (url, bucket, token) =>
        {
            using var store = new AsyncInfluxDBStore<Reading>();
            store.SetSettings(new Settings(url, bucket, token, Org));
            var query = Q(None, (AggregateFunction.Count, nameof(Reading.Count)), (AggregateFunction.Sum, nameof(Reading.Count)),
                (AggregateFunction.Sum, nameof(Reading.Total)), (AggregateFunction.Avg, nameof(Reading.Count)), (AggregateFunction.Min, nameof(Reading.Value)));

            Render(await store.AggregateAsync(query)).Should().Equal(Render(AggregateHelper.LinqAggregate(Array.Empty<Reading>(), query)));
        });
    }

    private sealed class NoRowsAsync : AsyncInfluxDBStore<Reading>
    {
        protected override Task<IEnumerable<Reading>> ReadCoreAsync(System.Linq.Expressions.Expression<Func<Reading, bool>>? filter = null,
            OrderBy<Reading>? orderBy = null, int? limit = null, int? offset = null, System.Threading.CancellationToken ct = default)
            => throw new InvalidOperationException("rows were read");
    }

    private sealed class NoRowsSync : InfluxDBStore<Reading>
    {
        protected override IEnumerable<Reading> ReadCore(System.Linq.Expressions.Expression<Func<Reading, bool>>? filter = null,
            OrderBy<Reading>? orderBy = null, int? limit = null, int? offset = null)
            => throw new InvalidOperationException("rows were read");
    }

    /// <summary>The native path reads no rows: with the row read made to throw, a native query answers and an in-memory one throws.</summary>
    [Fact]
    public async Task Live_a_native_aggregate_reads_no_rows_and_an_in_memory_one_does()
    {
        await WithBucket(async (url, bucket, token) =>
        {
            using var async = new NoRowsAsync();
            async.SetSettings(new Settings(url, bucket, token, Org));
            using var sync = new NoRowsSync();
            sync.SetSettings(new Settings(url, bucket, token, Org));
            await async.CreateAsync(Seed());
            var native = Q(BySensor, (AggregateFunction.Sum, nameof(Reading.Count)));
            var inMemory = Q(BySensor, (AggregateFunction.Sum, nameof(Reading.Value)));

            (await async.AggregateAsync(native)).Should().NotBeEmpty();
            sync.Aggregate(native).Should().NotBeEmpty();
            (await async.Awaiting(s => s.AggregateAsync(inMemory)).Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Contain("rows were read");
            sync.Invoking(s => s.Aggregate(inMemory)).Should().Throw<InvalidOperationException>().Which.Message.Should().Contain("rows were read");
        });
    }

    /// <summary>A double sum stays in memory, and still answers as it did.</summary>
    [Fact]
    public async Task Live_a_double_sum_still_answers_in_memory()
    {
        await WithBucket(async (url, bucket, token) =>
        {
            using var store = new AsyncInfluxDBStore<Reading>();
            store.SetSettings(new Settings(url, bucket, token, Org));
            await store.CreateAsync(Seed());
            var query = Q(BySensor, (AggregateFunction.Sum, nameof(Reading.Value)));

            Render(await store.AggregateAsync(query)).Should().Equal(Render(AggregateHelper.LinqAggregate(await store.ReadAsync(), query)));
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
        var bucket = await admin.GetBucketsApi().CreateBucketAsync("birko_task1188_" + Guid.NewGuid().ToString("N"), org.Id);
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
