using System.Linq;
using System;
using System.Threading.Tasks;
using Birko.BackgroundJobs;
using Birko.BackgroundJobs.MongoDB;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Birko.BackgroundJobs.MongoDB.Tests;

/// <summary>
/// TASK-662 and TASK-158 on a live MongoDB: the attempt budget (MaxRetries null = the policy, 0 = no retry) and the
/// guarded transitions (complete / fail only a claimed job, cancel only a pending one) against the real server's native
/// filter update. Gated on <c>BIRKO_MONGO_HOST</c>; skipped without it, failed under <c>BIRKO_REQUIRE_LIVE</c>.
/// </summary>
public class JobQueueLiveTests(ITestOutputHelper output) : IDisposable
{
    private readonly LiveDatabases _databases = new();   // TASK-1192: dropped when the class is disposed

    public void Dispose() => _databases.Dispose();

    private static readonly RetryPolicy Policy = new() { MaxRetries = 2, BaseDelay = TimeSpan.Zero, UseExponentialBackoff = false };

    private IJobQueue? Queue()
    {
        var server = Environment.GetEnvironmentVariable("BIRKO_MONGO_HOST");
        if (string.IsNullOrWhiteSpace(server))
        {
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE")))
                throw new InvalidOperationException("BIRKO_MONGO_HOST is not set but BIRKO_REQUIRE_LIVE is.");
            output.WriteLine("SKIPPED: BIRKO_MONGO_HOST not set.");
            return null;
        }
        return new MongoDBJobQueue(new Birko.Data.MongoDB.Stores.Settings(server, _databases.New()), Policy);
    }

    [Theory]
    [InlineData(null, 2)]
    [InlineData(0, 1)]
    [InlineData(3, 3)]
    public async Task The_attempt_budget_is_the_jobs_own_or_else_the_policys(int? maxRetries, int attempts)
    {
        if (Queue() is not { } queue) return;
        var id = await queue.EnqueueAsync(new JobDescriptor { JobType = "t", MaxRetries = maxRetries });
        (await queue.GetAsync(id))!.MaxRetries.Should().Be(maxRetries);

        var claims = 0;
        for (var i = 0; i < 80 && claims < 10; i++)
        {
            var job = await queue.DequeueAsync();
            if (job == null)
            {
                if ((await queue.GetAsync(id))!.Status == JobStatus.Dead) break;
                await Task.Delay(50);
                continue;
            }
            claims++;
            await queue.FailAsync(job.Guid, "boom");
        }

        claims.Should().Be(attempts);
        (await queue.GetAsync(id))!.Status.Should().Be(JobStatus.Dead);
    }

    [Fact]
    public async Task Transitions_act_only_on_the_status_they_belong_to()
    {
        if (Queue() is not { } queue) return;
        var pending = await queue.EnqueueAsync(new JobDescriptor { JobType = "p" });
        await queue.CompleteAsync(pending);
        (await queue.GetAsync(pending))!.Status.Should().Be(JobStatus.Pending, "an unclaimed job is not completed");
        (await queue.CancelAsync(pending)).Should().BeTrue();
        (await queue.CancelAsync(pending)).Should().BeFalse();

        var running = await queue.EnqueueAsync(new JobDescriptor { JobType = "r" });
        JobDescriptor? claimed = null;
        for (var i = 0; i < 40 && claimed == null; i++)
        {
            claimed = await queue.DequeueAsync();
            if (claimed == null) await Task.Delay(50);
        }
        claimed!.Guid.Should().Be(running);
        (await queue.CancelAsync(running)).Should().BeFalse("a running job is not cancelled");
        await queue.CompleteAsync(running);
        (await queue.GetAsync(running))!.Status.Should().Be(JobStatus.Completed);
    }

    // ── TASK-664: a job a dead worker left in Processing is reclaimed after the claim timeout ──

    private static readonly TimeSpan Task664Timeout = TimeSpan.FromMilliseconds(300);

    private MongoDBJobQueue Task664Queue(RetryPolicy policy)
        => new(new Birko.Data.MongoDB.Stores.Settings(Environment.GetEnvironmentVariable("BIRKO_MONGO_HOST")!, _databases.New()), policy, Task664Timeout);

    [Fact]
    public async Task TASK_664_an_abandoned_job_runs_again_after_the_claim_timeout()
    {
        if (Queue() is null) return;
        var queue = Task664Queue(new RetryPolicy { MaxRetries = 3, BaseDelay = TimeSpan.Zero, UseExponentialBackoff = false });
        var id = await queue.EnqueueAsync(new JobDescriptor { JobType = "t" });
        (await queue.DequeueAsync())!.Guid.Should().Be(id, "claimed by a worker that then dies");
        (await queue.DequeueAsync()).Should().BeNull("a job claimed just now is not reclaimed");
        await Task.Delay(Task664Timeout * 2);
        var again = await queue.DequeueAsync();
        again.Should().NotBeNull("a job held in Processing past the claim timeout is offered again");
        again!.Guid.Should().Be(id);
        again.AttemptCount.Should().Be(2);
        again.Status.Should().Be(JobStatus.Processing);
    }

    [Fact]
    public async Task TASK_664_an_abandoned_job_with_no_attempts_left_is_buried()
    {
        if (Queue() is null) return;
        var queue = Task664Queue(new RetryPolicy { MaxRetries = 3, BaseDelay = TimeSpan.Zero, UseExponentialBackoff = false });
        var id = await queue.EnqueueAsync(new JobDescriptor { JobType = "t", MaxRetries = 1 });
        (await queue.DequeueAsync())!.Guid.Should().Be(id);
        await Task.Delay(Task664Timeout * 2);
        (await queue.DequeueAsync()).Should().BeNull("its one attempt is spent");
        var job = await queue.GetAsync(id);
        job!.Status.Should().Be(JobStatus.Dead);
        job.LastError.Should().StartWith("Abandoned: held in Processing");
        job.CompletedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task TASK_664_racing_workers_reclaim_an_abandoned_job_once()
    {
        if (Queue() is null) return;
        var queue = Task664Queue(new RetryPolicy { MaxRetries = 3, BaseDelay = TimeSpan.Zero, UseExponentialBackoff = false });
        var id = await queue.EnqueueAsync(new JobDescriptor { JobType = "t" });
        (await queue.DequeueAsync())!.Guid.Should().Be(id);
        await Task.Delay(Task664Timeout * 2);
        using var start = new System.Threading.ManualResetEventSlim(false);
        var workers = System.Linq.Enumerable.Range(0, 6).Select(_ => Task.Run(async () => { start.Wait(); return await queue.DequeueAsync(); })).ToArray();
        start.Set();
        var got = await Task.WhenAll(workers);
        got.Count(j => j != null).Should().Be(1, "one worker wins the reclaim");
        (await queue.GetAsync(id))!.AttemptCount.Should().Be(2);
    }

    // ── TASK-900: the claim is stamped when it is written, not when the dequeue began (TASK-879, TASK-884) ──

    /// <summary>The real store, with a candidate read that takes longer than the claim timeout.</summary>
    private sealed class SlowCandidateReadStore : Birko.Data.MongoDB.Stores.AsyncMongoDBStore<Birko.BackgroundJobs.MongoDB.Models.MongoJobDescriptorModel>
    {
        protected override async Task<System.Collections.Generic.IEnumerable<Birko.BackgroundJobs.MongoDB.Models.MongoJobDescriptorModel>> ReadCoreAsync(
            System.Linq.Expressions.Expression<Func<Birko.BackgroundJobs.MongoDB.Models.MongoJobDescriptorModel, bool>>? filter = null,
            Birko.Data.Stores.OrderBy<Birko.BackgroundJobs.MongoDB.Models.MongoJobDescriptorModel>? orderBy = null,
            int? limit = null, int? offset = null, System.Threading.CancellationToken ct = default)
        {
            await Task.Delay(Task664Timeout + TimeSpan.FromMilliseconds(150), ct);
            return await base.ReadCoreAsync(filter, orderBy, limit, offset, ct);
        }
    }

    [Fact]
    public async Task TASK_900_a_claim_behind_a_slow_candidate_read_is_not_reclaimed_at_once()
    {
        if (Queue() is null) return;
        var store = new SlowCandidateReadStore();
        store.SetSettings(new Birko.Data.MongoDB.Stores.Settings(Environment.GetEnvironmentVariable("BIRKO_MONGO_HOST")!, _databases.New()));
        var queue = new MongoDBJobQueue(store, new RetryPolicy { MaxRetries = 3, BaseDelay = TimeSpan.Zero, UseExponentialBackoff = false }, Task664Timeout);
        var id = await queue.EnqueueAsync(new JobDescriptor { JobType = "t" });
        var claimed = await queue.DequeueAsync();
        var afterClaim = DateTime.UtcNow;
        claimed!.Guid.Should().Be(id);
        claimed.LastAttemptAt.Should().BeOnOrAfter(afterClaim - Task664Timeout, "the claim is stamped when it is written, after the candidate read");
        (await queue.DequeueAsync()).Should().BeNull("a job claimed just now is not reclaimed, however long the read that found it took");
        (await queue.GetAsync(id))!.AttemptCount.Should().Be(1);
    }

    // TASK-175 (SH-L018): the purge counts and deletes by filter on the server, keeping what is not terminal.
    [Fact]
    public async Task TASK_175_SH_L018_purge_deletes_terminal_jobs_by_filter()
    {
        if (Queue() is null) return;
        var queue = Task664Queue(new RetryPolicy());
        var done = await queue.EnqueueAsync(new JobDescriptor { JobType = "d" });
        (await queue.DequeueAsync())!.Guid.Should().Be(done);
        await queue.CompleteAsync(done);
        var pending = await queue.EnqueueAsync(new JobDescriptor { JobType = "p" });

        (await queue.PurgeAsync(TimeSpan.FromSeconds(-5))).Should().Be(1);
        (await queue.GetAsync(done)).Should().BeNull();
        (await queue.GetAsync(pending)).Should().NotBeNull();
    }
}
