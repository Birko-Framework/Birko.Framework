using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Linq.Expressions;
using System.Threading.Tasks;
using Birko.Data.Sync.Stores;
using Birko.Data.Stores;
using Birko.Data.Sync.Models;
using Birko.Data.Sync.Tests.TestInfrastructure;
using FluentAssertions;
using Xunit;

namespace Birko.Data.Sync.Tests;

/// <summary>TASK-177: SH-L055, L057, L058 on the async provider.</summary>
public class Task177SyncLowFindingsTests
{
    private sealed class CancellingStore : TestAsyncBulkStore
    {
        public CancellationTokenSource? Cts;
        protected override Task<Guid> CreateCoreAsync(TestSyncModel data, StoreDataDelegate<TestSyncModel>? storeDelegate = null, CancellationToken ct = default)
        {
            Cts!.Cancel();
            ct.ThrowIfCancellationRequested();
            return base.CreateCoreAsync(data, storeDelegate, ct);
        }
    }

    [Fact] // SH-L055
    public async Task A_cancellation_inside_an_item_is_reported_as_cancelled_not_as_an_item_error()
    {
        using var cts = new CancellationTokenSource();
        var local = new CancellingStore { Cts = cts };
        var remote = new TestAsyncBulkStore();
        await remote.CreateAsync(new TestSyncModel { Guid = Guid.NewGuid(), Name = "A" });
        await remote.CreateAsync(new TestSyncModel { Guid = Guid.NewGuid(), Name = "B" });
        var provider = new AsyncSyncProvider<TestAsyncBulkStore, TestSyncModel, TestSyncKnowledge>(local, remote, new TestAsyncSyncKnowledgeItemStore());

        var result = await provider.SyncAsync(new SyncOptions { Scope = "S", CancellationToken = cts.Token });

        result.Cancelled.Should().BeTrue();
        result.Errors.Should().NotContain(e => e.Message.StartsWith("Failed to sync item"));
    }

    [Fact] // SH-L057, SH-L058
    public async Task Progress_carries_the_counters_and_counts_each_entity_once()
    {
        var local = new TestAsyncBulkStore();
        var remote = new TestAsyncBulkStore();
        var shared = Guid.NewGuid();
        await local.CreateAsync(new TestSyncModel { Guid = shared, Name = "same" });
        await remote.CreateAsync(new TestSyncModel { Guid = shared, Name = "same" });
        await remote.CreateAsync(new TestSyncModel { Guid = Guid.NewGuid(), Name = "new" });
        var seen = new List<SyncProgress>();
        var provider = new AsyncSyncProvider<TestAsyncBulkStore, TestSyncModel, TestSyncKnowledge>(local, remote, new TestAsyncSyncKnowledgeItemStore());

        var result = await provider.SyncAsync(new SyncOptions { Scope = "S", OnProgress = p => seen.Add(p) });

        result.Cancelled.Should().BeFalse();
        var completed = seen.Last(p => p.Phase == SyncPhase.Completed);
        completed.TotalItems.Should().Be(2, "two entities, one of them on both sides");
        completed.CreatedItems.Should().Be(result.Created).And.BeGreaterThan(0);
    }

    private sealed class LazyKnowledgeStore : InMemoryAsyncStore<SyncKnowledgeItem>
    {
        public int Enumerations;
        protected override async Task<IEnumerable<SyncKnowledgeItem>> ReadCoreAsync(Expression<Func<SyncKnowledgeItem, bool>>? filter = null,
            OrderBy<SyncKnowledgeItem>? orderBy = null, int? limit = null, int? offset = null, CancellationToken ct = default)
        {
            var rows = (await base.ReadCoreAsync(filter, orderBy, limit, offset, ct)).ToList();
            return Lazy(rows);
        }
        private IEnumerable<SyncKnowledgeItem> Lazy(List<SyncKnowledgeItem> rows)
        {
            Enumerations++;
            foreach (var row in rows) yield return row;
        }
    }

    [Fact] // SH-L067
    public async Task The_last_sync_time_reads_the_scope_once()
    {
        var store = new LazyKnowledgeStore();
        await store.CreateAsync(new SyncKnowledgeItem { Scope = "S", LastSyncedAt = new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc) });
        var knowledge = new AsyncSyncKnowledgeStore(store);

        (await knowledge.GetLastSyncTimeAsync("S", CancellationToken.None)).Should().Be(new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc));
        store.Enumerations.Should().Be(1);
    }
}
