using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using InfluxDB.Client;
using InfluxDB.Client.Api.Domain;
using InfluxDB.Client.Writes;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.InfluxDB.Tests;

/// <summary>
/// TASK-910 (the user's decision, 2026-12-29: measure first, then decide): the cost of the store's point layout against the
/// candidate, live, through the raw client so both layouts run the same Flux.
/// <list type="bullet">
/// <item><b>Current</b> (<c>ModelToPoint</c>): the entity id is a tag, so every entity is its own series; every other property
/// is a field; the timestamp is the write time.</item>
/// <item><b>Candidate</b>: the id is a field; a declared low-cardinality property (<c>Kind</c>, 10 values) is a tag; the
/// timestamp is a property of the entity.</item>
/// </list>
/// Measures writing, reading everything, reading one entity by id, a count and sum grouped by <c>Kind</c>, and updating and
/// deleting one entity by id. Gated on <c>BIRKO_INFLUX_MEASURE</c> (point counts, e.g. <c>10000,100000</c>): a measurement,
/// not a check, and the large sizes run for minutes.
/// </summary>
public sealed class Task910InfluxLayoutMeasureTests
{
    private const string Org = "birko";
    private const string Measurement = "T910Point";
    private readonly ITestOutputHelper _output;
    public Task910InfluxLayoutMeasureTests(ITestOutputHelper output) => _output = output;

    public enum Layout { Current, Candidate }

    [Fact]
    public async Task Measure_both_layouts()
    {
        var sizes = Environment.GetEnvironmentVariable("BIRKO_INFLUX_MEASURE");
        if (string.IsNullOrWhiteSpace(sizes) || string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_INFLUX_HOST")))
        {
            _output.WriteLine("SKIPPED: set BIRKO_INFLUX_HOST and BIRKO_INFLUX_MEASURE (point counts) to measure.");
            return;
        }
        foreach (var n in sizes.Split(',').Select(int.Parse))
            foreach (var layout in new[] { Layout.Candidate, Layout.Current })
                await MeasureOne(layout, n);
    }

    /// <summary>The candidate's hazard, measured: two entities with the same tag values and timestamp are ONE point.</summary>
    [Fact]
    public async Task Candidate_entities_sharing_tags_and_timestamp_collide()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_INFLUX_HOST"))) return;
        await WithBucket(async (client, bucket) =>
        {
            var t = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            await Write(client, bucket, new[]
            {
                PointFor(Layout.Candidate, Guid.NewGuid(), "k1", 1, t),
                PointFor(Layout.Candidate, Guid.NewGuid(), "k1", 2, t),
            });
            var rows = await Rows(client, $"{From(bucket)} |> pivot(rowKey: [\"_time\"], columnKey: [\"_field\"], valueColumn: \"_value\")");
            _output.WriteLine($"MEASURE collision | wrote 2 entities, same Kind and timestamp | read {rows.Count}");
            rows.Should().HaveCount(1, "a point is identified by measurement, tag set and timestamp; the second overwrote the first");
        });
    }

    private async Task MeasureOne(Layout layout, int n)
    {
        await WithBucket(async (client, bucket) =>
        {
            var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var ids = Enumerable.Range(0, n).Select(_ => Guid.NewGuid()).ToArray();
            var probe = ids[n / 2];
            var watch = Stopwatch.StartNew();
            for (var i = 0; i < n; i += 5000)
                await Write(client, bucket, Enumerable.Range(i, Math.Min(5000, n - i))
                    .Select(k => PointFor(layout, ids[k], "k" + (k % 10), k % 100, start.AddMilliseconds(k))));
            var write = watch.ElapsedMilliseconds;

            watch.Restart();
            var all = await Rows(client, $"{From(bucket)} |> pivot(rowKey: [\"_time\"], columnKey: [\"_field\"], valueColumn: \"_value\")");
            var readAll = watch.ElapsedMilliseconds;
            all.Should().HaveCount(n);

            watch.Restart();
            var one = await Rows(client, ById(layout, bucket, probe));
            var readOne = watch.ElapsedMilliseconds;
            one.Should().HaveCount(1);

            watch.Restart();
            var groups = await Rows(client, layout == Layout.Candidate
                ? $"{From(bucket)} |> filter(fn: (r) => r._field == \"Score\") |> group(columns: [\"Kind\"]) |> sum()"
                : $"{From(bucket)} |> pivot(rowKey: [\"_time\"], columnKey: [\"_field\"], valueColumn: \"_value\") |> group(columns: [\"Kind\"]) |> sum(column: \"Score\")");
            var aggregate = watch.ElapsedMilliseconds;
            groups.Should().HaveCount(10);

            // Update by id: find the point's identity (timestamp, and the tag set), then write the point again over it.
            watch.Restart();
            var found = (await Rows(client, ById(layout, bucket, probe))).Single();
            var time = (DateTime)found.GetTimeInDateTime()!;
            var kind = (string)found.GetValueByKey("Kind");
            await Write(client, bucket, new[] { PointFor(layout, probe, kind, 999, time) });
            var update = watch.ElapsedMilliseconds;

            // Delete by id: the current layout names the id tag; the candidate's id is a field, which a delete predicate
            // cannot name, so it deletes the point's own timestamp within its tag set.
            watch.Restart();
            var deletes = client.GetDeleteApi();
            if (layout == Layout.Current)
                await deletes.Delete(DateTime.UnixEpoch, DateTime.UtcNow.AddYears(1), $"_measurement=\"{Measurement}\" AND Guid=\"{probe}\"", bucket, Org);
            else
                await deletes.Delete(time, time.AddTicks(1), $"_measurement=\"{Measurement}\" AND Kind=\"{kind}\"", bucket, Org);
            var delete = watch.ElapsedMilliseconds;
            (await Rows(client, ById(layout, bucket, probe))).Should().BeEmpty();

            _output.WriteLine($"MEASURE {layout} n={n} | write {write} ms | read all {readAll} ms | read by id {readOne} ms | "
                + $"sum by Kind {aggregate} ms | update by id {update} ms | delete by id {delete} ms");
        });
    }

    private static string From(string bucket)
        => $"from(bucket: \"{bucket}\") |> range(start: 0) |> filter(fn: (r) => r._measurement == \"{Measurement}\")";

    private static string ById(Layout layout, string bucket, Guid id) => layout == Layout.Current
        ? $"{From(bucket)} |> filter(fn: (r) => r.Guid == \"{id}\") |> pivot(rowKey: [\"_time\"], columnKey: [\"_field\"], valueColumn: \"_value\")"
        : $"{From(bucket)} |> pivot(rowKey: [\"_time\"], columnKey: [\"_field\"], valueColumn: \"_value\") |> filter(fn: (r) => r.Guid == \"{id}\")";

    private static PointData PointFor(Layout layout, Guid id, string kind, int score, DateTime entityTime)
    {
        var point = PointData.Measurement(Measurement).Field("Score", score);
        return layout == Layout.Current
            ? point.Tag("Guid", id.ToString()).Field("Kind", kind).Timestamp(DateTime.UtcNow.AddMinutes(-1).AddTicks(entityTime.Ticks % 10_000_000), WritePrecision.Ns)
            : point.Tag("Kind", kind).Field("Guid", id.ToString()).Timestamp(entityTime, WritePrecision.Ns);
    }

    private static async Task Write(global::InfluxDB.Client.InfluxDBClient client, string bucket, IEnumerable<PointData> points)
        => await client.GetWriteApiAsync().WritePointsAsync(points.ToList(), bucket, Org);

    private static async Task<List<global::InfluxDB.Client.Core.Flux.Domain.FluxRecord>> Rows(global::InfluxDB.Client.InfluxDBClient client, string flux)
        => (await client.GetQueryApi().QueryAsync(flux, Org)).SelectMany(t => t.Records).ToList();

    private async Task WithBucket(Func<global::InfluxDB.Client.InfluxDBClient, string, Task> body)
    {
        var host = Environment.GetEnvironmentVariable("BIRKO_INFLUX_HOST")!;
        var port = int.TryParse(Environment.GetEnvironmentVariable("BIRKO_INFLUX_PORT"), out var p) ? p : 8086;
        var options = new InfluxDBClientOptions($"http://{host}:{port}")
        {
            Username = Environment.GetEnvironmentVariable("BIRKO_INFLUX_USER") ?? "birko",
            Password = Environment.GetEnvironmentVariable("BIRKO_INFLUX_PASSWORD") ?? "birkopassword",
            Timeout = TimeSpan.FromMinutes(30),
        };
        using var client = new global::InfluxDB.Client.InfluxDBClient(options);
        var org = (await client.GetOrganizationsApi().FindOrganizationsAsync(org: Org)).First();
        var bucket = await client.GetBucketsApi().CreateBucketAsync("birko_task910_" + Guid.NewGuid().ToString("N"), org.Id);
        try { await body(client, bucket.Name); }
        finally { try { await client.GetBucketsApi().DeleteBucketAsync(bucket); } catch { } }
    }
}
