using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Birko.Data.RavenDB.Stores;
using Birko.Data.Stores;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.RavenDB.Tests.Stores;

/// <summary>
/// TASK-1075, measurement only: CI lost 6 of 80 parallel increments once (<see cref="Task827PatchTests"/>), and no local
/// run has (RavenDB 6.0.110 and 7.2.8: 0 of 1 600 reads missed, 0 increments lost in 20 runs). An increment reaches the
/// server only through the filtered read that finds the documents to patch (<c>RavenDBStore.TryPatch</c>), and a read
/// that finds nothing makes the update do nothing. This runs that pattern and counts, in the same run, the filtered
/// reads that missed the document and the increments lost: misses with losses point at the read, losses without misses
/// at the patch. It asserts nothing and runs only when <c>BIRKO_TASK1075_PROBE</c> is set (live-tests' measurement step);
/// its PROBE line is what the step reports.
/// </summary>
public sealed class Task1075ConcurrencyProbeTests : IDisposable
{
    private readonly RavenLive _live;
    private readonly ITestOutputHelper _output;

    public Task1075ConcurrencyProbeTests(ITestOutputHelper output)
    {
        _output = output;
        _live = new RavenLive(output);
    }

    public void Dispose() => _live.Dispose();

    [Fact]
    public void Probe_filtered_reads_and_increments_under_concurrent_patches()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("BIRKO_TASK1075_PROBE"))) return;
        if (!_live.Ready()) return;

        const int runs = 20;
        int misses = 0, reads = 0, lostRuns = 0, firstMisses = 0;
        long lost = 0;
        for (var n = 0; n < runs; n++)
        {
            var store = _live.Track((url, db) => new RavenDBStore<Task827PatchTests.Counter>(url, db));
            var guid = store.Create(new Task827PatchTests.Counter { Name = "c" });
            Parallel.For(0, 8, _ =>
            {
                for (var i = 0; i < 10; i++)
                {
                    var found = store.Read(x => x.Name == "c", null, null, null).Any();
                    Interlocked.Increment(ref reads);
                    if (!found)
                    {
                        Interlocked.Increment(ref misses);
                        if (i == 0) Interlocked.Increment(ref firstMisses);
                    }
                    store.Update(x => x.Name == "c", new PropertyUpdate<Task827PatchTests.Counter>().Increment(x => x.Hits, 1));
                }
            });
            var hits = store.Read(guid)!.Hits;
            if (hits != 80)
            {
                lostRuns++;
                lost += 80 - hits;
            }
        }
        _output.WriteLine($"PROBE filtered reads that missed the document {misses}/{reads} (on a thread's first read {firstMisses}); "
                          + $"runs with lost increments {lostRuns}/{runs}, increments lost {lost}");
    }
}
