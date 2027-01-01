using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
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
/// TASK-1187: in the original layout a read by id, ReadFirst and the single Read(filter) threw against a real server
/// (<c>last()</c> after a pivot reads <c>_value</c>, which the pivot removed), and the single read mapped only the first
/// table, one entity's series. The TASK-720 tests read by id through a fake query API only.
/// </summary>
public class Task1187InfluxSingleReadLiveTests
{
    private readonly ITestOutputHelper _output;
    public Task1187InfluxSingleReadLiveTests(ITestOutputHelper output) => _output = output;

    public class Doc : AbstractModel
    {
        public string? Name { get; set; }
        public double Score { get; set; }
    }

    private static Doc[] Seed() => new[] { new Doc { Name = "a", Score = 1 }, new Doc { Name = "b", Score = 2 }, new Doc { Name = "c", Score = 3 } };

    [Fact]
    public async Task Live_the_sync_store_reads_one_entity_by_id_and_by_filter()
    {
        await WithBucket((url, bucket, token) =>
        {
            using var store = new InfluxDBStore<Doc>();
            store.SetSettings(new Settings(url, bucket, token, Org));
            var seed = Seed();
            foreach (var doc in seed) store.Create(doc);

            foreach (var doc in seed) store.Read(doc.Guid!.Value).Should().BeEquivalentTo(doc);
            store.Read(Guid.NewGuid()).Should().BeNull();
            foreach (var doc in seed)
            {
                store.ReadFirst(x => x.Name == doc.Name).Should().BeEquivalentTo(doc);
                ((IReadStore<Doc>)store).Read(x => x.Name == doc.Name).Should().BeEquivalentTo(doc);
            }
            store.ReadFirst(x => x.Name == "none").Should().BeNull();
            return Task.CompletedTask;
        });
    }

    [Fact]
    public async Task Live_the_async_store_reads_one_entity_by_id_and_by_filter()
    {
        await WithBucket(async (url, bucket, token) =>
        {
            using var store = new AsyncInfluxDBStore<Doc>();
            store.SetSettings(new Settings(url, bucket, token, Org));
            var seed = Seed();
            foreach (var doc in seed) await store.CreateAsync(doc);

            foreach (var doc in seed) (await store.ReadAsync(doc.Guid!.Value)).Should().BeEquivalentTo(doc);
            (await store.ReadAsync(Guid.NewGuid())).Should().BeNull();
            foreach (var doc in seed)
            {
                (await store.ReadFirstAsync(x => x.Name == doc.Name)).Should().BeEquivalentTo(doc);
                (await ((IAsyncReadStore<Doc>)store).ReadAsync(x => x.Name == doc.Name)).Should().BeEquivalentTo(doc);
            }
        });
    }

    /// <summary>An updated entity is read as its latest point, by id and by filter.</summary>
    [Fact]
    public async Task Live_an_updated_entity_reads_as_its_latest_point()
    {
        await WithBucket(async (url, bucket, token) =>
        {
            using var store = new AsyncInfluxDBStore<Doc>();
            store.SetSettings(new Settings(url, bucket, token, Org));
            var doc = new Doc { Name = "a", Score = 1 };
            await store.CreateAsync(doc);
            await Task.Delay(5);
            doc.Score = 9;
            await store.UpdateAsync(doc);

            (await store.ReadAsync(doc.Guid!.Value))!.Score.Should().Be(9);
            (await store.ReadFirstAsync(x => x.Name == "a"))!.Score.Should().Be(9);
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
        var bucket = await admin.GetBucketsApi().CreateBucketAsync("birko_task1187_" + Guid.NewGuid().ToString("N"), org.Id);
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
