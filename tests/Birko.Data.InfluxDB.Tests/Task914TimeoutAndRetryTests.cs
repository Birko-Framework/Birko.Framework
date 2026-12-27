using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Birko.Data.InfluxDB.Stores;
using Birko.Data.Models;
using FluentAssertions;
using InfluxDB.Client;
using InfluxDB.Client.Api.Domain;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.InfluxDB.Tests;

public class T914Point : AbstractModel
{
    public string? Kind { get; set; }
    public int? Score { get; set; }
}

/// <summary>
/// TASK-914. Measured by TASK-908: a client timeout reaches the store as <c>TaskCanceledException</c> → <c>IOException</c> →
/// <c>SocketException 995</c>, with no <c>TimeoutException</c> in it. So (1) it surfaced as a bare
/// <see cref="OperationCanceledException"/>, which a caller cannot tell from its own cancellation (rule 9), and (2)
/// <see cref="Settings.IsTransientException"/> never saw a timeout, so a <see cref="Settings.RetryPolicy"/> never retried
/// one. (3) <see cref="Settings.LoadFrom(Settings)"/> dropped the <see cref="Settings.RetryPolicy"/>.
/// </summary>
public sealed class Task914TimeoutAndRetryTests
{
    private const string Org = "birko";
    private readonly ITestOutputHelper _output;
    public Task914TimeoutAndRetryTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void LoadFrom_copies_the_retry_policy()
    {
        var policy = new RetryPolicy { MaxRetries = 4, BaseDelay = TimeSpan.FromMilliseconds(7) };
        var source = new Settings("http://h:8086", "b", "t", "o") { RetryPolicy = policy };

        var copy = new Settings();
        copy.LoadFrom(source);
        var baseCopy = new Settings();
        baseCopy.LoadFrom((Birko.Configuration.Settings)source);

        copy.RetryPolicy.Should().BeSameAs(policy);
        baseCopy.RetryPolicy.Should().BeSameAs(policy);
    }

    /// <summary>Counts what the store asked about, so a retry is observable.</summary>
    private sealed class CountingSettings : Settings
    {
        public CountingSettings(string url, string bucket, string token) : base(url, bucket, token, Org) { }
        public int Retried;
        public override bool IsTransientException(Exception ex)
        {
            var transient = base.IsTransientException(ex);
            if (transient) Interlocked.Increment(ref Retried);
            return transient;
        }
    }

    [Fact]
    public async Task A_timeout_is_a_TimeoutException_and_a_cancellation_stays_one()
    {
        await WithSeededBucket(2_000, async (url, bucket, token) =>
        {
            var timedOut = new AsyncInfluxDBStore<T914Point>();
            timedOut.SetSettings(new Settings(url, bucket, token, Org) { RequestTimeout = TimeSpan.FromMilliseconds(1) });
            var read = async () => await timedOut.ReadAsync();
            var thrown = (await read.Should().ThrowAsync<Exception>()).Which;
            for (Exception? e = thrown; e != null; e = e.InnerException) _output.WriteLine($"CHAIN {e.GetType().FullName}: {e.Message.Split('\n')[0]}");
            if (thrown.InnerException is global::InfluxDB.Client.Core.Exceptions.HttpException he) _output.WriteLine($"CHAIN status={he.Status}");
            thrown.Should().NotBeAssignableTo<OperationCanceledException>("a caller must tell a timeout from its own cancellation");
            thrown.InnerException.Should().BeOfType<TimeoutException>().Which.Message.Should().Contain("RequestTimeout");

            var store = new AsyncInfluxDBStore<T914Point>();
            store.SetSettings(new Settings(url, bucket, token, Org) { RequestTimeout = TimeSpan.FromMinutes(1) });
            using var cancelled = new CancellationTokenSource();
            cancelled.Cancel();
            var cancelledRead = async () => await store.ReadAsync(ct: cancelled.Token);
            await cancelledRead.Should().ThrowAsync<OperationCanceledException>();
        });
    }

    [Fact]
    public async Task A_timeout_is_retried_by_the_retry_policy()
    {
        await WithSeededBucket(2_000, async (url, bucket, token) =>
        {
            var settings = new CountingSettings(url, bucket, token)
            {
                RequestTimeout = TimeSpan.FromMilliseconds(1),
                RetryPolicy = new RetryPolicy { MaxRetries = 2, BaseDelay = TimeSpan.FromMilliseconds(5), UseExponentialBackoff = false },
            };
            var store = new AsyncInfluxDBStore<T914Point>();
            store.SetSettings(settings);

            var read = async () => await store.ReadAsync();
            (await read.Should().ThrowAsync<InvalidOperationException>()).WithInnerException<TimeoutException>();
            // The bucket check on first use goes through the same policy: it may time out and recover on a retry before the
            // read spends both of its own (measured: 2 or 3 across runs), so the count is the read's 2 plus at most the check's 2.
            settings.Retried.Should().BeInRange(2, 4, "a timeout is retried by the policy");
        });
    }

    private async Task WithSeededBucket(int points, Func<string, string, string, Task> body)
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
        var bucket = await admin.GetBucketsApi().CreateBucketAsync("birko_task914_" + Guid.NewGuid().ToString("N"), org.Id);
        var resource = new PermissionResource(type: PermissionResource.TypeBuckets, id: bucket.Id, orgID: org.Id);
        var token = await admin.GetAuthorizationsApi().CreateAuthorizationAsync(org.Id, new List<Permission>
        {
            new(Permission.ActionEnum.Read, resource),
            new(Permission.ActionEnum.Write, resource),
        });
        try
        {
            var writer = new AsyncInfluxDBStore<T914Point>();
            writer.SetSettings(new Settings(url, bucket.Name, token.Token, Org) { RequestTimeout = TimeSpan.FromMinutes(1) });
            await writer.CreateAsync(Enumerable.Range(0, points).Select(k => new T914Point { Kind = "k" + (k % 10), Score = k % 100 }).ToList());
            await body(url, bucket.Name, token.Token);
        }
        finally
        {
            try { await admin.GetAuthorizationsApi().DeleteAuthorizationAsync(token); } catch { }
            try { await admin.GetBucketsApi().DeleteBucketAsync(bucket); } catch { }
        }
    }
}
