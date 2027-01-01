using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Birko.Data.Migrations.InfluxDB;
using Birko.Data.Migrations.InfluxDB.Context;
using FluentAssertions;
using InfluxDB.Client;
using InfluxDB.Client.Api.Domain;
using InfluxDB.Client.Writes;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.Migrations.InfluxDB.Tests;

/// <summary>
/// TASK-1176 (CR-M109): <c>CountDocuments</c> counts points, live. A point with two fields is one point, and a point in the
/// future or before 1970 is still in the bucket. Gated on BIRKO_INFLUX_HOST.
/// </summary>
public sealed class Task1176CountLiveTests : IDisposable
{
    private const string Org = "birko";
    private readonly string _bucket = "t1176_" + Guid.NewGuid().ToString("N").Substring(0, 12);
    private readonly ITestOutputHelper _output;
    private readonly InfluxDBClient? _client;

    public Task1176CountLiveTests(ITestOutputHelper output)
    {
        _output = output;
        var host = Environment.GetEnvironmentVariable("BIRKO_INFLUX_HOST");
        if (string.IsNullOrWhiteSpace(host))
        {
            const string message = "SKIPPED: no live InfluxDB. Set BIRKO_INFLUX_HOST; set BIRKO_REQUIRE_LIVE to make its absence a failure.";
            _output.WriteLine(message);
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE"))) throw new InvalidOperationException(message);
            return;
        }
        var port = int.TryParse(Environment.GetEnvironmentVariable("BIRKO_INFLUX_PORT"), out var p) ? p : 8086;
        var user = Environment.GetEnvironmentVariable("BIRKO_INFLUX_USER") ?? "birko";
        var password = Environment.GetEnvironmentVariable("BIRKO_INFLUX_PASSWORD") ?? "birkopassword";
        _client = new InfluxDBClient(new InfluxDBClientOptions($"http://{host}:{port}") { Username = user, Password = password });
        var orgId = _client.GetOrganizationsApi().FindOrganizationsAsync(org: Org).GetAwaiter().GetResult().Single().Id;
        _client.GetBucketsApi().CreateBucketAsync(_bucket, (BucketRetentionRules?)null, orgId).GetAwaiter().GetResult();
    }

    public void Dispose()
    {
        if (_client == null) return;
        var buckets = _client.GetBucketsApi();
        foreach (var bucket in buckets.FindBucketsAsync(limit: 100).GetAwaiter().GetResult().Where(b => b.Name == _bucket))
        {
            try { buckets.DeleteBucketAsync(bucket).GetAwaiter().GetResult(); } catch { }
        }
        _client.Dispose();
    }

    private void Write(PointData point) => _client!.GetWriteApiAsync().WritePointAsync(point, _bucket, Org).GetAwaiter().GetResult();

    [Fact]
    public void A_point_with_two_fields_counts_once()
    {
        if (_client == null) return;
        var now = DateTime.UtcNow.AddMinutes(-5);
        for (var i = 0; i < 10; i++)
            Write(PointData.Measurement("m").Tag("host", "h" + i).Field("cpu", i).Field("mem", i * 2).Timestamp(now.AddSeconds(i), WritePrecision.Ns));

        new InfluxDBDataMigrator(_client, Org).CountDocuments(_bucket).Should().Be(10);
    }

    private sealed class Mig : IMigration
    {
        public Mig(long version) => Version = version;
        public long Version { get; }
        public string Name => "m" + Version;
        public string Description => "TASK-1176";
        public DateTime CreatedAt => new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        public void Up(Birko.Data.Migrations.Context.IMigrationContext context) { }
        public void Down(Birko.Data.Migrations.Context.IMigrationContext context) { }
    }

    /// <summary>
    /// TASK-1176 (CR-M108): the migration store's async members work through the SDK's own async calls, with the caller's
    /// token: a full round trip through them alone, and a cancelled token refused.
    /// </summary>
    [Fact]
    public async Task The_async_migration_store_members_round_trip_on_their_own()
    {
        if (_client == null) return;
        var store = new InfluxMigrationStore(_client, Org, _bucket);

        await store.InitializeAsync();
        await store.RecordMigrationAsync(new Mig(3));
        await store.RecordMigrationAsync(new Mig(7));
        (await store.GetAppliedVersionsAsync()).Should().BeEquivalentTo(new long[] { 3, 7 });
        (await store.GetCurrentVersionAsync()).Should().Be(7);

        await store.RemoveMigrationAsync(new Mig(7));
        (await store.GetCurrentVersionAsync()).Should().Be(3);
        store.GetAppliedVersions().Should().BeEquivalentTo(new long[] { 3 }, "the sync half reads what the async half wrote");

        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        await FluentActions.Awaiting(() => store.GetAppliedVersionsAsync(cancelled.Token)).Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public void Points_in_the_future_and_before_1970_are_counted()
    {
        if (_client == null) return;
        foreach (var at in new[] { DateTime.UtcNow.AddHours(-1), DateTime.UtcNow.AddDays(30), new DateTime(1900, 1, 1, 0, 0, 0, DateTimeKind.Utc) })
            Write(PointData.Measurement("m").Field("v", 1).Timestamp(at, WritePrecision.Ns));

        new InfluxDBDataMigrator(_client, Org).CountDocuments(_bucket).Should().Be(3);
    }
}

/// <summary>
/// TASK-1176 (CR-M108), the structural half: the InfluxDB migrations block on the SDK only in <c>InfluxSync</c>. A blocking
/// call or a <c>Task.FromResult</c> wrapper anywhere else in the project fails this test (offline, over the source, as
/// MigrationBookkeepingDurabilityTests reads the store's source).
/// </summary>
public class Task1176NoBlockingOutsideInfluxSyncTests
{
    private static DirectoryInfo ProjectDirectory()
    {
        for (var probe = new DirectoryInfo(AppContext.BaseDirectory); probe != null; probe = probe.Parent)
            foreach (var root in new[] { probe.FullName, Path.Combine(probe.FullName, "Framework") })
            {
                var candidate = Path.Combine(root, "Birko.Data.Migrations.InfluxDB");
                if (Directory.Exists(candidate)) return new DirectoryInfo(candidate);
            }
        throw new InvalidOperationException("Birko.Data.Migrations.InfluxDB not found above " + AppContext.BaseDirectory);
    }

    [Fact]
    public void Only_InfluxSync_blocks_and_no_async_member_wraps_a_sync_one()
    {
        var offenders = ProjectDirectory().GetFiles("*.cs", SearchOption.AllDirectories)
            .Where(f => f.Name != "InfluxSync.cs")
            .SelectMany(f => System.IO.File.ReadAllLines(f.FullName).Select((line, i) => (f.Name, Line: i + 1, Text: line)))
            .Where(l => l.Text.Contains(".GetAwaiter().GetResult()") || l.Text.Contains("Task.FromResult("))
            .Select(l => $"{l.Name}:{l.Line}")
            .ToList();

        offenders.Should().BeEmpty("a sync member blocks through InfluxSync and an async member awaits the SDK");
    }
}
