using System;
using System.Collections.Generic;
using System.Diagnostics;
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
/// TASK-1184 (EPIC-026): both layouts measured through the store (TASK-910 measured the raw client), and native Flux aggregation
/// for the opt-in layout beside the store's in-memory aggregate (TASK-908's question). Gated on <c>BIRKO_INFLUX_MEASURE</c>
/// ("layout:points,…", e.g. <c>current:10000,declared:1000000</c>): a measurement, not a check; the large sizes run for minutes.
/// </summary>
public sealed class Task1184InfluxStoreMeasureTests
{
    private readonly ITestOutputHelper _output;
    public Task1184InfluxStoreMeasureTests(ITestOutputHelper output) => _output = output;

    public class CurrentPoint : AbstractModel
    {
        public string? Kind { get; set; }
        public double Value { get; set; }
        public DateTime At { get; set; }
    }

    public class DeclaredPoint : AbstractModel
    {
        [InfluxTimestamp] public DateTime At { get; set; }
        [InfluxTag] public string? Kind { get; set; }
        public double Value { get; set; }
    }

    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly AggregateQuery<CurrentPoint> CurrentSum = new()
    {
        GroupByFields = new[] { nameof(CurrentPoint.Kind) },
        Aggregates = new[] { new AggregateField(AggregateFunction.Sum, nameof(CurrentPoint.Value), "s") },
    };
    private static readonly AggregateQuery<DeclaredPoint> DeclaredSum = new()
    {
        GroupByFields = new[] { nameof(DeclaredPoint.Kind) },
        Aggregates = new[] { new AggregateField(AggregateFunction.Sum, nameof(DeclaredPoint.Value), "s") },
    };

    [Fact]
    public async Task Measure_both_layouts_through_the_store()
    {
        var spec = Environment.GetEnvironmentVariable("BIRKO_INFLUX_MEASURE");
        if (string.IsNullOrWhiteSpace(spec) || string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_INFLUX_HOST")))
        {
            _output.WriteLine("SKIPPED: set BIRKO_INFLUX_HOST and BIRKO_INFLUX_MEASURE (layout:points,...) to measure.");
            return;
        }
        foreach (var item in spec.Split(','))
        {
            var (layout, n) = (item.Split(':')[0], int.Parse(item.Split(':')[1]));
            if (layout == "current") await MeasureCurrent(n); else await MeasureDeclared(n);
        }
    }

    private static Settings SettingsFor(string url, string bucket, string token)
        => new(url, bucket, token, Org) { RequestTimeout = TimeSpan.FromMinutes(30) };

    private async Task MeasureCurrent(int n)
    {
        await WithBucket(async (url, bucket, token, client) =>
        {
            using var store = new AsyncInfluxDBStore<CurrentPoint>();
            store.SetSettings(SettingsFor(url, bucket, token));
            var w = Stopwatch.StartNew();
            var probe = Guid.Empty;
            for (var i = 0; i < n; i += 5000)
            {
                var batch = Enumerable.Range(i, Math.Min(5000, n - i)).Select(k => new CurrentPoint { Kind = "k" + (k % 10), Value = k % 100, At = Start.AddMilliseconds(k) }).ToList();
                await store.CreateAsync(batch);
                if (i <= n / 2 && n / 2 < i + batch.Count) probe = batch[n / 2 - i].Guid!.Value;
            }
            var write = w.ElapsedMilliseconds;
            w.Restart(); var all = (await store.ReadAsync()).Count(); var readAll = w.ElapsedMilliseconds;
            w.Restart(); var one = await store.ReadAsync(probe); var readOne = w.ElapsedMilliseconds;
            w.Restart(); var sums = await store.AggregateAsync(CurrentSum); var agg = w.ElapsedMilliseconds;
            one!.Value = 1;
            w.Restart(); await store.UpdateAsync(one); var update = w.ElapsedMilliseconds;
            w.Restart(); await store.DeleteAsync(one); var delete = w.ElapsedMilliseconds;
            all.Should().Be(n);
            _output.WriteLine($"MEASURE | {n} | current | write {write} | read all {readAll} | read by id {readOne} | sum by Kind (store) {agg} | native - | update by id {update} | delete by id {delete} | groups {sums.Count}");
        });
    }

    private async Task MeasureDeclared(int n)
    {
        await WithBucket(async (url, bucket, token, client) =>
        {
            using var store = new AsyncInfluxDBStore<DeclaredPoint>();
            store.SetSettings(SettingsFor(url, bucket, token));
            var w = Stopwatch.StartNew();
            var probe = Guid.Empty;
            for (var i = 0; i < n; i += 5000)
            {
                var batch = Enumerable.Range(i, Math.Min(5000, n - i)).Select(k => new DeclaredPoint { Kind = "k" + (k % 10), Value = k % 100, At = Start.AddMilliseconds(k) }).ToList();
                await store.CreateAsync(batch);
                if (i <= n / 2 && n / 2 < i + batch.Count) probe = batch[n / 2 - i].Guid!.Value;
            }
            var write = w.ElapsedMilliseconds;
            w.Restart(); var all = (await store.ReadAsync()).Count(); var readAll = w.ElapsedMilliseconds;
            w.Restart(); var one = await store.ReadAsync(probe); var readOne = w.ElapsedMilliseconds;
            w.Restart(); var sums = await store.AggregateAsync(DeclaredSum); var agg = w.ElapsedMilliseconds;

            var flux = $"from(bucket: \"{bucket}\") |> {InfluxReadPlan.WholeRange} "
                + "|> filter(fn: (r) => r._measurement == \"DeclaredPoint\" and r._field == \"Value\") |> group(columns: [\"Kind\"]) |> sum()";
            w.Restart();
            var native = (await client.GetQueryApi().QueryAsync(flux, Org)).SelectMany(t => t.Records)
                .ToDictionary(r => (string)r.Values["Kind"], r => Convert.ToDouble(r.GetValue()));
            var nativeMs = w.ElapsedMilliseconds;

            one!.Value = 1;
            w.Restart(); await store.UpdateAsync(one); var update = w.ElapsedMilliseconds;
            w.Restart(); await store.DeleteAsync(one); var delete = w.ElapsedMilliseconds;

            all.Should().Be(n);
            native.Should().BeEquivalentTo(sums.ToDictionary(r => (string)r.Values["Kind"]!, r => Convert.ToDouble(r.Values["s"])), "native Flux and the store answer the same");
            _output.WriteLine($"MEASURE | {n} | declared | write {write} | read all {readAll} | read by id {readOne} | sum by Kind (store) {agg} | native {nativeMs} | update by id {update} | delete by id {delete} | groups {sums.Count}");
        });
    }

    private const string Org = "birko";

    private async Task WithBucket(Func<string, string, string, global::InfluxDB.Client.InfluxDBClient, Task> body)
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
        var bucket = await admin.GetBucketsApi().CreateBucketAsync("birko_task1184_" + Guid.NewGuid().ToString("N"), org.Id);
        var resource = new PermissionResource(type: PermissionResource.TypeBuckets, id: bucket.Id, orgID: org.Id);
        var token = await admin.GetAuthorizationsApi().CreateAuthorizationAsync(org.Id, new List<Permission>
        {
            new(Permission.ActionEnum.Read, resource),
            new(Permission.ActionEnum.Write, resource),
        });
        try
        {
            using var client = new global::InfluxDB.Client.InfluxDBClient(url, token.Token);
            await body(url, bucket.Name, token.Token, client);
        }
        finally
        {
            try { await admin.GetAuthorizationsApi().DeleteAuthorizationAsync(token); } catch { }
            try { await admin.GetBucketsApi().DeleteBucketAsync(bucket); } catch { }
        }
    }
}
