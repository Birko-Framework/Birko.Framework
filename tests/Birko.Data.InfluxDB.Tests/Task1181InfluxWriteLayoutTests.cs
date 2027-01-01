using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Birko.Data.InfluxDB.Attributes;
using Birko.Data.InfluxDB.Stores;
using Birko.Data.Models;
using FluentAssertions;
using InfluxDB.Client;
using InfluxDB.Client.Api.Domain;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.InfluxDB.Tests;

/// <summary>
/// TASK-1181 (EPIC-026): an opted-in model is written in the new layout — its declared tags as tags, the id and every other
/// property as fields, the declared timestamp as the point's time — and a model without a declaration is written byte for
/// byte as before. A batch holding two items that would be one point is refused before anything is written; the operations
/// the new layout does not have yet refuse a declared model (rule 55).
/// </summary>
public class Task1181InfluxWriteLayoutTests
{
    private readonly ITestOutputHelper _output;
    public Task1181InfluxWriteLayoutTests(ITestOutputHelper output) => _output = output;

    public enum Kind { Alpha, Beta }
    public enum Level { Low, High }

    public class Sample : AbstractModel
    {
        public string? Name { get; set; } public int Count { get; set; } public long Big { get; set; } public float F { get; set; }
        public double D { get; set; } public decimal M { get; set; } public bool B { get; set; } public DateTime At { get; set; }
        public Guid Ref { get; set; } public Kind K { get; set; } public int? Missing { get; set; } public string? Spaced { get; set; }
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

    private static readonly DateTime T = new(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
    private static readonly Guid Id = Guid.Parse("11111111-2222-3333-4444-555555555555");

    private static string WithoutTime(string line) => Regex.Replace(line, " [0-9]+$", "");

    /// <summary>The original layout, pinned as it was before TASK-1181 (captured from the code at 9d0ac2de).</summary>
    [Fact]
    public void A_model_without_a_declaration_is_written_as_before()
    {
        var sample = new Sample
        {
            Guid = Id, Name = "n", Count = 3, Big = 5_000_000_000, F = 1.5f, D = 2.25, M = 3.5m, B = true, At = T,
            Ref = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee"), K = Kind.Beta, Spaced = "a b,c=d\"e",
        };

        WithoutTime(InfluxPoints.ToPoint(sample, "Sample").ToLineProtocol()).Should().Be(
            "Sample,Guid=11111111-2222-3333-4444-555555555555 At=\"2026-01-02T03:04:05.0000000Z\",B=true,Big=5000000000i,Count=3i,"
            + "D=2.25,F=1.5,K=\"Beta\",M=3.5,Name=\"n\",Ref=\"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee\",Spaced=\"a b,c=d\\\"e\"");
    }

    [Fact]
    public void A_declared_model_is_written_with_its_tags_its_id_as_a_field_and_its_timestamp()
    {
        var line = InfluxPoints.ToPoint(new Reading { Guid = Id, At = T, Sensor = "s1", Level = Level.High, Value = 2.5 }, "Reading").ToLineProtocol();

        var ns = (T - DateTime.UnixEpoch).Ticks * 100;
        line.Should().Be($"Reading,Level=High,Sensor=s1 Guid=\"{Id}\",Value=2.5 {ns}");
    }

    [Fact]
    public void A_timestamp_is_converted_to_the_instant_it_names()
    {
        var local = InfluxPoints.ToPoint(new Reading { Guid = Id, At = T.ToLocalTime(), Value = 1 }, "Reading").ToLineProtocol();
        var offset = InfluxPoints.ToPoint(new OffsetReading { Guid = Id, At = new DateTimeOffset(2026, 1, 2, 5, 4, 5, TimeSpan.FromHours(2)), Calibrated = true }, "OffsetReading").ToLineProtocol();

        var ns = ((T - DateTime.UnixEpoch).Ticks * 100).ToString();
        local.Should().EndWith(" " + ns);
        offset.Should().Be($"OffsetReading,Calibrated=true Guid=\"{Id}\",Value=0i {ns}");
    }

    [Fact]
    public void A_timestamp_of_unspecified_kind_is_refused_by_name()
    {
        var act = () => InfluxPoints.ToPoint(new Reading { Guid = Id, At = new DateTime(2026, 1, 2), Value = 1 }, "Reading");

        act.Should().Throw<InvalidOperationException>().Which.Message.Should().Contain("Reading.At").And.Contain("unspecified kind");
    }

    [Fact]
    public void A_null_or_empty_tag_is_left_off()
    {
        InfluxPoints.ToPoint(new Reading { Guid = Id, At = T, Sensor = null, Value = 1 }, "Reading").ToLineProtocol()
            .Should().StartWith("Reading,Level=Low Guid=");
        InfluxPoints.ToPoint(new Reading { Guid = Id, At = T, Sensor = "", Value = 1 }, "Reading").ToLineProtocol()
            .Should().StartWith("Reading,Level=Low Guid=");
    }

    [Fact]
    public void A_batch_with_two_items_that_are_one_point_is_refused_naming_both()
    {
        var batch = new[]
        {
            new Reading { Guid = Guid.NewGuid(), At = T, Sensor = "s1", Value = 1 },
            new Reading { Guid = Guid.NewGuid(), At = T, Sensor = "s2", Value = 2 },
            new Reading { Guid = Guid.NewGuid(), At = T, Sensor = "s1", Value = 3 },
        };

        var act = () => InfluxPoints.RequireDistinctPoints(batch);

        act.Should().Throw<ArgumentException>().Which.Message.Should()
            .Contain("items 0 (" + batch[0].Guid + ") and 2 (" + batch[2].Guid + ")").And.Contain("Sensor=s1").And.Contain("Nothing was written");
    }

    [Fact]
    public void Distinct_points_and_the_original_layout_are_never_refused()
    {
        var distinct = new[]
        {
            new Reading { Guid = Guid.NewGuid(), At = T, Sensor = "s1" },
            new Reading { Guid = Guid.NewGuid(), At = T.AddTicks(1), Sensor = "s1" },
            new Reading { Guid = Guid.NewGuid(), At = T, Sensor = "s1", Level = Level.High },
        };
        var original = new[] { new Sample { Guid = Guid.NewGuid(), At = T }, new Sample { Guid = Guid.NewGuid(), At = T } };

        ((Action)(() => InfluxPoints.RequireDistinctPoints(distinct))).Should().NotThrow();
        ((Action)(() => InfluxPoints.RequireDistinctPoints(original))).Should().NotThrow();
    }

    [Fact]
    public async Task Both_stores_refuse_reading_a_declared_model_until_it_is_built()
    {
        var sync = () => new InfluxDBStore<Reading>().Read(Guid.NewGuid());
        sync.Should().Throw<NotSupportedException>().Which.Message.Should().Contain("Reading").And.Contain("EPIC-026");

        var async = () => new AsyncInfluxDBStore<Reading>().ReadAsync(Guid.NewGuid());
        (await async.Should().ThrowAsync<NotSupportedException>()).Which.Message.Should().Contain("EPIC-026");
    }

    // ── live ──

    [Fact]
    public async Task Live_a_declared_model_is_written_in_the_new_layout_by_both_stores()
    {
        await WithBucket(async (url, bucket, token, client) =>
        {
            using var sync = new InfluxDBStore<Reading>();
            sync.SetSettings(new Settings(url, bucket, token, Org));
            using var async = new AsyncInfluxDBStore<Reading>();
            async.SetSettings(new Settings(url, bucket, token, Org));

            var one = new Reading { At = T, Sensor = "s1", Level = Level.High, Value = 1.5 };
            sync.Create(one);
            await async.CreateAsync(new Reading { At = T.AddSeconds(1), Sensor = "s1", Value = 2.5 });
            sync.Create(new[] { new Reading { At = T.AddSeconds(2), Sensor = "s2", Value = 3.5 }, new Reading { At = T.AddSeconds(3), Sensor = "s2", Value = 4.5 } });
            await async.CreateAsync(new[] { new Reading { At = T.AddSeconds(4), Sensor = "s3", Value = 5.5 } });

            var rows = await Rows(client, bucket);
            rows.Should().HaveCount(5);
            var first = rows.Single(r => (DateTime)r["_time"]! == T);
            first["Sensor"].Should().Be("s1");
            first["Level"].Should().Be("High");
            first["Guid"].Should().Be(one.Guid.ToString());
            first["Value"].Should().Be(1.5);
            rows.Select(r => (string)r["_measurement"]!).Distinct().Should().Equal("Reading");
        });
    }

    [Fact]
    public async Task Live_a_bulk_write_with_two_items_that_are_one_point_writes_nothing()
    {
        await WithBucket(async (url, bucket, token, client) =>
        {
            using var sync = new InfluxDBStore<Reading>();
            sync.SetSettings(new Settings(url, bucket, token, Org));
            using var async = new AsyncInfluxDBStore<Reading>();
            async.SetSettings(new Settings(url, bucket, token, Org));
            Reading[] Batch() => new[]
            {
                new Reading { At = T, Sensor = "s1", Value = 1 },
                new Reading { At = T.AddSeconds(1), Sensor = "s1", Value = 2 },
                new Reading { At = T, Sensor = "s1", Value = 3 },
            };

            ((Action)(() => sync.Create(Batch()))).Should().Throw<ArgumentException>().Which.Message.Should().Contain("items 0");
            (await ((Func<Task>)(() => async.CreateAsync(Batch()))).Should().ThrowAsync<ArgumentException>()).Which.Message.Should().Contain("items 0");

            (await Rows(client, bucket)).Should().BeEmpty();
        });
    }

    /// <summary>A point that cannot be built is refused as itself, before the write, not wrapped as a failed write.</summary>
    [Fact]
    public async Task Live_a_timestamp_of_unspecified_kind_is_refused_by_both_stores_as_itself()
    {
        await WithBucket(async (url, bucket, token, client) =>
        {
            using var sync = new InfluxDBStore<Reading>();
            sync.SetSettings(new Settings(url, bucket, token, Org));
            using var async = new AsyncInfluxDBStore<Reading>();
            async.SetSettings(new Settings(url, bucket, token, Org));
            var unspecified = new DateTime(2026, 1, 2);

            ((Action)(() => sync.Create(new Reading { At = unspecified }))).Should().Throw<InvalidOperationException>()
                .Which.Message.Should().Contain("unspecified kind");
            (await ((Func<Task>)(() => async.CreateAsync(new Reading { At = unspecified }))).Should().ThrowAsync<InvalidOperationException>())
                .Which.Message.Should().Contain("unspecified kind");
            (await Rows(client, bucket)).Should().BeEmpty();
        });
    }

    [Fact]
    public async Task Live_every_operation_the_new_layout_does_not_have_yet_refuses()
    {
        await WithBucket(async (url, bucket, token, _) =>
        {
            using var sync = new InfluxDBStore<Reading>();
            sync.SetSettings(new Settings(url, bucket, token, Org));
            using var async = new AsyncInfluxDBStore<Reading>();
            async.SetSettings(new Settings(url, bucket, token, Org));
            var stored = new Reading { At = T, Sensor = "s1", Value = 1 };
            sync.Create(stored);

            var syncCalls = new Action[]
            {
                () => sync.Read(stored.Guid!.Value), () => sync.Read(x => x.Sensor == "s1"), () => sync.Read(), () => sync.Count(),
                () => sync.Update(stored), () => sync.Update(new[] { stored }), () => sync.Delete(stored), () => sync.Delete(new[] { stored }),
            };
            foreach (var call in syncCalls) call.Should().Throw<NotSupportedException>().Which.Message.Should().Contain("EPIC-026");

            var asyncCalls = new Func<Task>[]
            {
                () => async.ReadAsync(stored.Guid!.Value), () => async.ReadAsync(x => x.Sensor == "s1"), () => async.ReadAsync(), () => async.CountAsync(),
                () => async.UpdateAsync(stored), () => async.UpdateAsync(new[] { stored }), () => async.DeleteAsync(stored), () => async.DeleteAsync(new[] { stored }),
            };
            foreach (var call in asyncCalls) (await call.Should().ThrowAsync<NotSupportedException>()).Which.Message.Should().Contain("EPIC-026");
        });
    }

    /// <summary>
    /// The check against stored data, measured (the task's decision rests on it): the latency of one write, against one write
    /// preceded by the existence query a stored-data collision check would need, over a bucket already holding points.
    /// Gated on <c>BIRKO_INFLUX_MEASURE</c> (the stored point count): a measurement, not a check.
    /// </summary>
    [Fact]
    public async Task Measure_a_write_against_a_checked_write()
    {
        var size = Environment.GetEnvironmentVariable("BIRKO_INFLUX_MEASURE");
        if (string.IsNullOrWhiteSpace(size) || string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_INFLUX_HOST")))
        {
            _output.WriteLine("SKIPPED: set BIRKO_INFLUX_HOST and BIRKO_INFLUX_MEASURE (stored point count) to measure.");
            return;
        }
        var stored = int.Parse(size.Split(',')[0]);
        await WithBucket(async (url, bucket, token, client) =>
        {
            using var store = new AsyncInfluxDBStore<Reading>();
            store.SetSettings(new Settings(url, bucket, token, Org));
            for (var i = 0; i < stored; i += 5000)
                await store.CreateAsync(Enumerable.Range(i, Math.Min(5000, stored - i))
                    .Select(k => new Reading { At = T.AddMilliseconds(k), Sensor = "s" + (k % 10), Value = k }).ToList());

            const int n = 200;
            var later = T.AddDays(1);
            await store.CreateAsync(new Reading { At = later.AddDays(1), Sensor = "warm", Value = 0 });
            var plain = Stopwatch.StartNew();
            for (var i = 0; i < n; i++) await store.CreateAsync(new Reading { At = later.AddMilliseconds(i), Sensor = "p", Value = i });
            plain.Stop();

            var checkedWrite = Stopwatch.StartNew();
            for (var i = 0; i < n; i++)
            {
                var at = later.AddHours(1).AddMilliseconds(i);
                var flux = $"from(bucket: \"{bucket}\") |> range(start: {at:yyyy-MM-ddTHH:mm:ss.fffZ}, stop: {at.AddMilliseconds(1):yyyy-MM-ddTHH:mm:ss.fffZ}) "
                    + "|> filter(fn: (r) => r._measurement == \"Reading\" and r.Sensor == \"c\" and r.Level == \"Low\") |> limit(n: 1)";
                var existing = await client.GetQueryApi().QueryAsync(flux, Org);
                existing.Should().BeEmpty();
                await store.CreateAsync(new Reading { At = at, Sensor = "c", Value = i });
            }
            checkedWrite.Stop();
            _output.WriteLine($"MEASURE stored={stored} n={n} | write {plain.Elapsed.TotalMilliseconds / n:F2} ms | query+write {checkedWrite.Elapsed.TotalMilliseconds / n:F2} ms");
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
        var bucket = await admin.GetBucketsApi().CreateBucketAsync("birko_task1181_" + Guid.NewGuid().ToString("N"), org.Id);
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

    private static async Task<List<Dictionary<string, object?>>> Rows(global::InfluxDB.Client.InfluxDBClient client, string bucket)
    {
        var flux = $"from(bucket: \"{bucket}\") |> range(start: 1677-09-22T00:00:00Z, stop: 2262-04-11T00:00:00Z) "
            + "|> pivot(rowKey: [\"_time\"], columnKey: [\"_field\"], valueColumn: \"_value\")";
        var tables = await client.GetQueryApi().QueryAsync(flux, Org);
        return tables.SelectMany(t => t.Records).Select(r => r.Values.ToDictionary(v => v.Key, v => (object?)(v.Key == "_time" ? r.GetTimeInDateTime() : v.Value))).ToList();
    }
}
