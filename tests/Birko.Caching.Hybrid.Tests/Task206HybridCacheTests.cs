using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Birko.Caching;
using Birko.Caching.Hybrid;
using Birko.Caching.Memory;
using FluentAssertions;
using Xunit;

namespace Birko.Caching.Hybrid.Tests;

/// <summary>
/// TASK-206 — <see cref="HybridCacheOptions.FallbackToL1OnL2Failure"/> absorbs an L2 outage, not a refusal, and reports
/// what it absorbs. Before, every L2 exception was absorbed silently: a Redis L2 refusing an unprefixed clear (TASK-117)
/// left L2 uncleared while the call reported success.
/// </summary>
public sealed class Task206HybridCacheTests : IDisposable
{
    private readonly MemoryCache _l1 = new();

    public void Dispose() => _l1.Dispose();

    /// <summary>An L2 that throws what it is given on every operation.</summary>
    private sealed class ThrowingCache(Func<Exception> error) : ICache
    {
        public Task<CacheResult<T>> GetAsync<T>(string key, CancellationToken ct = default) => throw error();
        public Task SetAsync<T>(string key, T value, CacheEntryOptions? options = null, CancellationToken ct = default) => throw error();
        public Task RemoveAsync(string key, CancellationToken ct = default) => throw error();
        public Task<bool> ExistsAsync(string key, CancellationToken ct = default) => throw error();
        public Task<T> GetOrSetAsync<T>(string key, Func<CancellationToken, Task<T>> factory, CacheEntryOptions? options = null,
            CancellationToken ct = default) => throw error();
        public Task RemoveByPrefixAsync(string prefix, CancellationToken ct = default) => throw error();
        public Task ClearAsync(CancellationToken ct = default) => throw error();
        public void Dispose() { }
    }

    private sealed class RefusedByTest(string message) : CacheRefusedException(message);

    private HybridCache Hybrid(Func<Exception> error, List<HybridCacheL2Failure>? reports = null, Action<HybridCacheL2Failure>? onFailure = null)
        => new(_l1, new ThrowingCache(error), new HybridCacheOptions
        {
            FallbackToL1OnL2Failure = true,
            OnL2Failure = onFailure ?? (reports is null ? null : reports.Add),
        });

    [Fact]
    public async Task A_refused_L2_clear_throws_and_L1_is_still_cleared()
    {
        await _l1.SetAsync("k", "local");
        using var sut = Hybrid(() => new RefusedByTest("no KeyPrefix"));

        await FluentActions.Awaiting(() => sut.ClearAsync()).Should().ThrowAsync<CacheRefusedException>()
            .WithMessage("no KeyPrefix", "before, it was absorbed: L1 cleared, L2 not, and the call reported success");
        (await _l1.ExistsAsync("k")).Should().BeFalse("the local copies are removed whatever the L2 did");
    }

    [Theory]
    [InlineData("argument")]
    [InlineData("not-supported")]
    [InlineData("refused")]
    public async Task A_misconfiguration_or_misuse_is_not_absorbed(string kind)
    {
        var reports = new List<HybridCacheL2Failure>();
        Exception Error() => kind switch
        {
            "argument" => new ArgumentException("bad key"),
            "not-supported" => new NotSupportedException("no prefix scan"),
            _ => new RefusedByTest("refused"),
        };
        using var sut = Hybrid(Error, reports);

        await FluentActions.Awaiting(() => sut.GetAsync<string>("k")).Should().ThrowAsync<Exception>();
        await FluentActions.Awaiting(() => sut.RemoveByPrefixAsync("p")).Should().ThrowAsync<Exception>();
        reports.Should().BeEmpty("a failure that propagates is the caller's to see; only absorbed ones are reported");
    }

    [Theory]
    [InlineData("connection")]
    [InlineData("timeout")]
    public async Task An_outage_is_still_absorbed_and_reported(string kind)
    {
        var reports = new List<HybridCacheL2Failure>();
        Exception Error() => kind == "timeout" ? new TimeoutException("L2 timed out") : new InvalidOperationException("L2 unavailable");
        using var sut = Hybrid(Error, reports);
        await _l1.SetAsync("k", "local");

        (await sut.GetAsync<string>("k")).Value.Should().Be("local", "an L1 hit never asks the L2");
        (await sut.GetAsync<string>("gone")).HasValue.Should().BeFalse("not in L1, and the L2 cannot be asked");
        await sut.SetAsync("k2", "v");
        await sut.RemoveAsync("k2");
        (await sut.ExistsAsync("nope")).Should().BeFalse("not in L1, and the L2 cannot be asked");
        (await sut.GetOrSetAsync("k3", _ => Task.FromResult("made"))).Should().Be("made");
        await sut.RemoveByPrefixAsync("pre");
        await sut.ClearAsync();

        reports.Select(r => $"{r.Operation}:{r.Key}").Should().BeEquivalentTo(
            ["Get:gone", "Set:k2", "Remove:k2", "Exists:nope", "GetOrSet:k3", "Set:k3", "RemoveByPrefix:pre", "Clear:"],
            "GetOrSet stores what its factory made through Set, which reports its own L2 failure");

        reports.Should().Contain(r => r.Operation == "Remove" && r.Key == "k2");
        reports.Should().Contain(r => r.Operation == "Exists" && r.Key == "nope");
        reports.Should().Contain(r => r.Operation == "GetOrSet" && r.Key == "k3");
        reports.Should().Contain(r => r.Operation == "RemoveByPrefix" && r.Key == "pre");
        reports.Should().Contain(r => r.Operation == "Clear" && r.Key == null);
        reports.Should().OnlyContain(r => r.Exception.Message.Contains("L2"));
    }

    [Fact]
    public async Task With_no_handler_an_absorbed_failure_is_a_trace_warning()
    {
        var key = "t206-" + Guid.NewGuid().ToString("N");
        var listener = new CapturingListener(key);
        Trace.Listeners.Add(listener);
        try
        {
            using var sut = Hybrid(() => new InvalidOperationException("L2 unavailable"));
            await sut.RemoveAsync(key);
        }
        finally
        {
            Trace.Listeners.Remove(listener);
        }

        listener.Lines.Should().ContainSingle().Which.Should().Contain("L2 Remove").And.Contain("L2 unavailable");
    }

    [Fact]
    public async Task A_handler_that_throws_does_not_fail_the_cache_call()
    {
        using var sut = Hybrid(() => new InvalidOperationException("L2 unavailable"), onFailure: _ => throw new InvalidOperationException("handler bug"));
        await _l1.SetAsync("k", "local");

        (await sut.GetAsync<string>("k")).Value.Should().Be("local");
        await sut.ClearAsync();
    }

    [Fact]
    public async Task With_the_flag_off_nothing_is_absorbed_or_reported()
    {
        var reports = new List<HybridCacheL2Failure>();
        using var sut = new HybridCache(_l1, new ThrowingCache(() => new InvalidOperationException("L2 unavailable")),
            new HybridCacheOptions { FallbackToL1OnL2Failure = false, OnL2Failure = reports.Add });

        await FluentActions.Awaiting(() => sut.ClearAsync()).Should().ThrowAsync<InvalidOperationException>();
        reports.Should().BeEmpty();
    }

    [Fact]
    public async Task The_callers_own_cancellation_still_propagates_and_an_L2_timeout_cancellation_is_absorbed()
    {
        var reports = new List<HybridCacheL2Failure>();
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        using var sut = Hybrid(() => new OperationCanceledException("L2 gave up"), reports);

        await FluentActions.Awaiting(() => sut.GetAsync<string>("k", cts.Token)).Should().ThrowAsync<OperationCanceledException>();
        (await sut.GetAsync<string>("k")).HasValue.Should().BeFalse("a cancellation the caller did not ask for is an outage");
        reports.Should().ContainSingle(r => r.Operation == "Get");
    }

    /// <summary>Lines carrying this test's own key only, so a parallel test's trace output is not counted (rule 61).</summary>
    private sealed class CapturingListener(string marker) : TraceListener
    {
        public List<string> Lines { get; } = [];
        public override void Write(string? message) { }
        public override void WriteLine(string? message) { if (message?.Contains(marker) == true) lock (Lines) Lines.Add(message); }
        public override void TraceEvent(TraceEventCache? eventCache, string source, TraceEventType eventType, int id, string? message)
            => WriteLine(message);
    }
}
