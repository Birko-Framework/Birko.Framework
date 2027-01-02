using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Birko.Data.Exceptions;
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
/// TASK-1183 (EPIC-026): an opted-in model is updated and deleted by id. Its id is a field and a Flux delete predicate names
/// only tags and time, so the stored point is found by id, then overwritten (same key), replaced (a new time or tag: the old
/// point is deleted, or the entity would appear twice) or deleted by its key. The update-miss contract holds: an id that is
/// not stored is reported. A delete that could also remove another entity's point (a tag left empty cannot be named) refuses.
/// </summary>
public class Task1183InfluxUpdateDeleteLayoutTests
{
    private readonly ITestOutputHelper _output;
    public Task1183InfluxUpdateDeleteLayoutTests(ITestOutputHelper output) => _output = output;

    public enum Level { Low, High }

    public class Reading : AbstractModel
    {
        [InfluxTimestamp] public DateTime At { get; set; }
        [InfluxTag] public string? Sensor { get; set; }
        [InfluxTag] public Level Level { get; set; }
        public double Value { get; set; }
    }

    private static readonly DateTime T = new(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);

    private static InfluxDBStore<Reading> Sync(string url, string bucket, string token)
    {
        var store = new InfluxDBStore<Reading>();
        store.SetSettings(new Settings(url, bucket, token, Org));
        return store;
    }

    private static AsyncInfluxDBStore<Reading> Async(string url, string bucket, string token)
    {
        var store = new AsyncInfluxDBStore<Reading>();
        store.SetSettings(new Settings(url, bucket, token, Org));
        return store;
    }

    [Fact]
    public async Task Live_an_update_that_keeps_the_key_overwrites_the_point()
    {
        await WithBucket(async (url, bucket, token, client) =>
        {
            using var store = Sync(url, bucket, token);
            var r = new Reading { At = T, Sensor = "s1", Value = 1 };
            store.Create(r);

            r.Value = 5;
            store.Update(r);

            var rows = await Rows(client, bucket);
            rows.Should().ContainSingle().Which["Value"].Should().Be(5.0);
        });
    }

    [Fact]
    public async Task Live_an_update_that_moves_the_timestamp_leaves_one_point()
    {
        await WithBucket(async (url, bucket, token, client) =>
        {
            using var store = Async(url, bucket, token);
            var r = new Reading { At = T, Sensor = "s1", Value = 1 };
            await store.CreateAsync(r);

            r.At = T.AddHours(1);
            await store.UpdateAsync(r);

            (await Rows(client, bucket)).Should().ContainSingle().Which["_time"].Should().Be(T.AddHours(1));
            (await store.ReadAsync(r.Guid!.Value))!.At.Should().Be(T.AddHours(1));
        });
    }

    [Fact]
    public async Task Live_an_update_that_changes_a_tag_leaves_one_point()
    {
        await WithBucket(async (url, bucket, token, client) =>
        {
            using var store = Sync(url, bucket, token);
            var r = new Reading { At = T, Sensor = "s1", Level = Level.Low, Value = 1 };
            store.Create(r);

            r.Sensor = "s2";
            r.Level = Level.High;
            store.Update(new[] { r });

            var row = (await Rows(client, bucket)).Should().ContainSingle().Which;
            row["Sensor"].Should().Be("s2");
            row["Level"].Should().Be("High");
        });
    }

    /// <summary>
    /// The old point has no Sensor; the new one adds it at the same time. A delete by the old key (Level=Low at T) matches the new
    /// point too, so the old one must go first: written first, the new point was deleted with it.
    /// </summary>
    [Fact]
    public async Task Live_an_update_that_adds_a_tag_at_the_same_time_keeps_the_new_point()
    {
        await WithBucket(async (url, bucket, token, client) =>
        {
            using var store = Async(url, bucket, token);
            var r = new Reading { At = T, Sensor = null, Level = Level.Low, Value = 1 };
            await store.CreateAsync(r);

            r.Sensor = "s1";
            await store.UpdateAsync(r);

            (await Rows(client, bucket)).Should().ContainSingle().Which["Sensor"].Should().Be("s1");
        });
    }

    [Fact]
    public async Task Live_an_update_of_an_id_that_is_not_stored_is_reported_and_writes_nothing()
    {
        await WithBucket(async (url, bucket, token, client) =>
        {
            using var sync = Sync(url, bucket, token);
            using var async = Async(url, bucket, token);
            var orphan = new Reading { Guid = Guid.NewGuid(), At = T, Sensor = "x", Value = 1 };

            sync.Invoking(s => s.Update(orphan)).Should().Throw<EntityNotFoundException>().Which.Guids.Should().Equal(orphan.Guid!.Value);
            (await async.Awaiting(s => s.UpdateAsync(orphan)).Should().ThrowAsync<EntityNotFoundException>()).Which.Guids.Should().Equal(orphan.Guid!.Value);
            (await Rows(client, bucket)).Should().BeEmpty();
        });
    }

    [Fact]
    public async Task Live_a_bulk_update_with_one_missing_entity_updates_the_rest_and_names_the_missing()
    {
        await WithBucket(async (url, bucket, token, client) =>
        {
            using var store = Async(url, bucket, token);
            var stored = new Reading { At = T, Sensor = "s1", Value = 1 };
            await store.CreateAsync(stored);
            var orphan = new Reading { Guid = Guid.NewGuid(), At = T, Sensor = "x", Value = 2 };

            stored.Value = 7;
            (await store.Awaiting(s => s.UpdateAsync(new[] { stored, orphan })).Should().ThrowAsync<EntityNotFoundException>())
                .Which.Guids.Should().Equal(orphan.Guid!.Value);

            (await Rows(client, bucket)).Should().ContainSingle().Which["Value"].Should().Be(7.0);
        });
    }

    [Fact]
    public async Task Live_save_of_an_id_that_is_not_stored_creates_it()
    {
        await WithBucket(async (url, bucket, token, client) =>
        {
            using var store = Async(url, bucket, token);
            var r = new Reading { Guid = Guid.NewGuid(), At = T, Sensor = "s1", Value = 3 };

            await store.SaveAsync(r);

            (await store.ReadAsync(r.Guid!.Value))!.Value.Should().Be(3);
        });
    }

    [Fact]
    public async Task Live_a_delete_removes_exactly_the_entity_and_a_missing_key_is_a_no_op()
    {
        await WithBucket(async (url, bucket, token, client) =>
        {
            using var sync = Sync(url, bucket, token);
            using var async = Async(url, bucket, token);
            var a = new Reading { At = T, Sensor = "s1", Level = Level.Low, Value = 1 };
            var b = new Reading { At = T, Sensor = "s2", Level = Level.Low, Value = 2 };
            var c = new Reading { At = T.AddMinutes(1), Sensor = "s1", Level = Level.Low, Value = 3 };
            sync.Create(new[] { a, b, c });

            sync.Delete(a);
            await async.DeleteAsync(x => x.Value > 2.5);
            sync.Delete(new Reading { Guid = Guid.NewGuid(), At = T });

            (await Rows(client, bucket)).Select(r => r["Guid"]).Should().Equal(b.Guid.ToString());
        });
    }

    /// <summary>
    /// A has no Sensor; B has one, at the same time and Level. A delete of A names Level=Low at T, which matches B too, so it
    /// refuses and changes nothing; an update of A that moves it refuses the same way.
    /// </summary>
    [Fact]
    public async Task Live_a_delete_that_would_remove_another_entity_refuses()
    {
        await WithBucket(async (url, bucket, token, client) =>
        {
            using var store = Sync(url, bucket, token);
            var a = new Reading { At = T, Sensor = null, Level = Level.Low, Value = 1 };
            var b = new Reading { At = T, Sensor = "s1", Level = Level.Low, Value = 2 };
            store.Create(new[] { a, b });

            store.Invoking(s => s.Delete(a)).Should().Throw<InvalidOperationException>()
                .Which.Message.Should().Contain(a.Guid.ToString()).And.Contain(b.Guid.ToString()).And.Contain("Nothing was changed");
            a.At = T.AddHours(1);
            store.Invoking(s => s.Update(a)).Should().Throw<InvalidOperationException>().Which.Message.Should().Contain("Nothing was changed");

            (await Rows(client, bucket)).Should().HaveCount(2);
        });
    }

    [Fact]
    public async Task Live_a_bulk_update_whose_items_would_be_one_point_is_refused()
    {
        await WithBucket(async (url, bucket, token, client) =>
        {
            using var store = Sync(url, bucket, token);
            var a = new Reading { At = T, Sensor = "s1", Value = 1 };
            var b = new Reading { At = T.AddMinutes(1), Sensor = "s1", Value = 2 };
            store.Create(new[] { a, b });

            b.At = T;
            store.Invoking(s => s.Update(new[] { a, b })).Should().Throw<ArgumentException>().Which.Message.Should().Contain("Nothing was written");

            (await Rows(client, bucket)).Should().HaveCount(2);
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
        var bucket = await admin.GetBucketsApi().CreateBucketAsync("birko_task1183_" + Guid.NewGuid().ToString("N"), org.Id);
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
