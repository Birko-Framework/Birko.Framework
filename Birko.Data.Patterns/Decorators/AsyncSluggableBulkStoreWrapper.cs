using Birko.Data.Patterns.Models;
using Birko.Data.Stores;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;

namespace Birko.Data.Patterns.Decorators;

/// <summary>
/// Async bulk store wrapper that normalizes and ensures slug uniqueness on Create/Update.
/// </summary>
public class AsyncSluggableBulkStoreWrapper<TStore, T> : AsyncSluggableStoreWrapper<TStore, T>, IAsyncBulkStore<T>, IAsyncAggregatableStore<T>
    where TStore : IAsyncBulkStore<T>
    where T : Data.Models.AbstractModel, ISluggable
{
    /// <summary>Forwards aggregation: this decorator does not scope reads (TASK-631).</summary>
    public Task<IReadOnlyList<AggregateResult>> AggregateAsync(AggregateQuery<T> query, CancellationToken ct = default)
        => StoreChain.AggregateThrough(_innerStore, query, ct);

    public AsyncSluggableBulkStoreWrapper(TStore innerStore) : base(innerStore) { }

    public Task<IEnumerable<T>> ReadAsync(CancellationToken ct = default)
        => _innerStore.ReadAsync(ct);

    public Task<IEnumerable<T>> ReadAsync(Expression<Func<T, bool>>? filter, OrderBy<T>? orderBy = null, int? limit = null, int? offset = null, CancellationToken ct = default)
        => _innerStore.ReadAsync(filter, orderBy, limit, offset, ct);

    public async Task CreateAsync(IEnumerable<T> data, StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
    {
        // CR-M124: materialize once — the slug is resolved/mutated in the foreach and the same items
        // must be what's persisted; a lazy source enumerated twice would persist unmutated objects.
        var items = data as IReadOnlyList<T> ?? data.ToList();
        for (var attempt = 1; ; attempt++)
        {
            var batchSlugs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in items)
            {
                await ResolveSlugAsync(item, excludeId: null, batchSlugs, ct).ConfigureAwait(false);
                batchSlugs.Add(item.Slug!);
            }
            try
            {
                // TASK-694: a savepoint only while this attempt can still be retried; a null store runs the write as is.
                await Birko.Data.Stores.RetryableWrite.RunAsync(attempt < MaxSlugAttempts ? _innerStore : null, () => _innerStore.CreateAsync(items, storeDelegate, ct), ct).ConfigureAwait(false);
                return;
            }
            catch (Birko.Data.Exceptions.StoreUniqueViolationException violation) when (attempt < MaxSlugAttempts)
            {
                // TASK-632: retried only while nothing of the batch is stored (a store whose collection create is not
                // atomic may have written a prefix, which a retry would create twice) and a slug is what collided.
                if (await Birko.Data.Exceptions.StoreException.ProbeAfterRefusalAsync(() => AnyStoredAsync(items, ct), violation).ConfigureAwait(false)
                    || !await Birko.Data.Exceptions.StoreException.ProbeAfterRefusalAsync(() => AnySlugHeldAsync(items, ct), violation).ConfigureAwait(false)) throw;
            }
        }
    }

    private async Task<bool> AnyStoredAsync(IReadOnlyList<T> items, CancellationToken ct)
    {
        var guids = items.Where(i => i.Guid != null).Select(i => i.Guid).ToList();
        return guids.Count > 0 && await _innerStore.CountAsync(x => guids.Contains(x.Guid), ct).ConfigureAwait(false) > 0;
    }

    private async Task<bool> AnySlugHeldAsync(IReadOnlyList<T> items, CancellationToken ct)
    {
        foreach (var item in items)
        {
            if (await SlugHeldAsync(item.Slug, item.Guid, ct).ConfigureAwait(false)) return true;
        }
        return false;
    }

    public async Task UpdateAsync(IEnumerable<T> data, StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
    {
        // Resolve slugs sequentially against the shared inner store. Firing ResolveSlugAsync
        // concurrently (Task.WhenAll) issued overlapping ReadAsync calls on one store instance,
        // which connection-stateful backends (SQL connectors, file-based JSON/XML) cannot serve
        // safely; it also skipped per-batch uniqueness tracking so two updated rows could receive
        // the same slug, and the ContinueWith/Unwrap ran the inner update even if resolution
        // faulted (CR-H075). Materialize once so a lazy source isn't enumerated twice.
        var items = data as IReadOnlyList<T> ?? data.ToList();
        for (var attempt = 1; ; attempt++)
        {
            var batchSlugs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in items)
            {
                await ResolveSlugAsync(item, item.Guid, batchSlugs, ct).ConfigureAwait(false);
                batchSlugs.Add(item.Slug!);
            }
            try
            {
                // TASK-694: a savepoint only while this attempt can still be retried; a null store runs the write as is.
                await Birko.Data.Stores.RetryableWrite.RunAsync(attempt < MaxSlugAttempts ? _innerStore : null, () => _innerStore.UpdateAsync(items, storeDelegate, ct), ct).ConfigureAwait(false);
                return;
            }
            catch (Birko.Data.Exceptions.StoreUniqueViolationException violation) when (attempt < MaxSlugAttempts)
            {
                // An update is idempotent, so a partly applied batch is safe to write again (TASK-632).
                if (!await Birko.Data.Exceptions.StoreException.ProbeAfterRefusalAsync(() => AnySlugHeldAsync(items, ct), violation).ConfigureAwait(false)) throw;
            }
        }
    }

    public Task UpdateAsync(Expression<Func<T, bool>> filter, Action<T> updateAction, CancellationToken ct = default)
        => _innerStore.UpdateAsync(filter, updateAction, ct);

    public Task UpdateAsync(Expression<Func<T, bool>> filter, PropertyUpdate<T> updates, CancellationToken ct = default)
        => _innerStore.UpdateAsync(filter, updates, ct);

    public Task DeleteAsync(IEnumerable<T> data, CancellationToken ct = default)
        => _innerStore.DeleteAsync(data, ct);

    public Task DeleteAsync(Expression<Func<T, bool>> filter, CancellationToken ct = default)
        => _innerStore.DeleteAsync(filter, ct);
}
