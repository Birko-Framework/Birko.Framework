using Birko.Data.Models;
using Birko.Data.Stores;
using Birko.Configuration;
using Birko.Time;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;

namespace Birko.Data.Patterns.Decorators;

/// <summary>
/// Async bulk store wrapper that automatically sets CreatedAt/UpdatedAt/PrevUpdatedAt timestamps.
/// </summary>
public class AsyncTimestampBulkStoreWrapper<TStore, T> : AsyncTimestampStoreWrapper<TStore, T>, IAsyncBulkStore<T>, IAsyncAggregatableStore<T>
    where TStore : IAsyncBulkStore<T>
    where T : AbstractModel, ITimestamped
{
    /// <summary>Forwards aggregation: this decorator does not scope reads (TASK-631).</summary>
    public Task<IReadOnlyList<AggregateResult>> AggregateAsync(AggregateQuery<T> query, CancellationToken ct = default)
        => StoreChain.AggregateThrough(_innerStore, query, ct);

    public AsyncTimestampBulkStoreWrapper(TStore innerStore, IDateTimeProvider clock) : base(innerStore, clock) { }

    public Task<IEnumerable<T>> ReadAsync(CancellationToken ct = default) => _innerStore.ReadAsync(ct);

    public Task<IEnumerable<T>> ReadAsync(Expression<Func<T, bool>>? filter, OrderBy<T>? orderBy = null, int? limit = null, int? offset = null, CancellationToken ct = default)
    {
        return _innerStore.ReadAsync(filter, orderBy, limit, offset, ct);
    }

    public Task CreateAsync(IEnumerable<T> data, StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        return _innerStore.CreateAsync(data.Select(item =>
        {
            TimestampStamp.OnCreate(item, now);
            return item;
        }).ToList(), storeDelegate, ct);
    }

    public async Task UpdateAsync(IEnumerable<T> data, StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
    {
        if (AuditSuppression.IsActive) { await _innerStore.UpdateAsync(data, storeDelegate, ct).ConfigureAwait(false); return; } // TASK-677
        var now = _clock.UtcNow;
        var items = data.ToList();
        // SH-L300: the stored UpdatedAt of every entity, in one read.
        var ids = items.Where(x => x?.Guid != null).Select(x => x.Guid).ToList();
        var stored = ids.Count == 0
            ? new Dictionary<Guid, DateTime>()
            : (await _innerStore.ReadAsync(x => ids.Contains(x.Guid), null, null, null, ct).ConfigureAwait(false))
                .Where(x => x.Guid != null).ToDictionary(x => x.Guid!.Value, x => x.UpdatedAt);
        foreach (var item in items)
            TimestampStamp.OnUpdate(item, item.Guid is Guid id && stored.TryGetValue(id, out var at) ? at : null, now);
        await _innerStore.UpdateAsync(items, storeDelegate, ct).ConfigureAwait(false);
    }

    public Task UpdateAsync(Expression<Func<T, bool>> filter, Action<T> updateAction, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(updateAction); // SH-L305: refused at the boundary, not as a NullReferenceException inside
        if (AuditSuppression.IsActive) return _innerStore.UpdateAsync(filter, updateAction, ct); // TASK-677
        var now = _clock.UtcNow;
        return _innerStore.UpdateAsync(filter, item =>
        {
            var stored = item.UpdatedAt; // the item is the store's, read before the action can change it (SH-L300)
            updateAction(item);
            TimestampStamp.OnUpdate(item, stored, now);
        }, ct);
    }

    public Task UpdateAsync(Expression<Func<T, bool>> filter, PropertyUpdate<T> updates, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(updates); // SH-L305: refused at the boundary, not as a NullReferenceException inside
        // TASK-677: a write that is not an edit (NotAnEdit, [NotAuditedField] columns only, a suppression scope).
        if (updates.IsExemptFromStamping) return _innerStore.UpdateAsync(filter, updates, ct);
        // SH-M322 (TASK-159): stamp a copy; the caller's update is theirs.
        updates = updates.Clone().Set(x => x.UpdatedAt, _clock.UtcNow);
        return _innerStore.UpdateAsync(filter, updates, ct);
    }

    public Task DeleteAsync(IEnumerable<T> data, CancellationToken ct = default) => _innerStore.DeleteAsync(data, ct);
    public Task DeleteAsync(Expression<Func<T, bool>> filter, CancellationToken ct = default) => _innerStore.DeleteAsync(filter, ct);
}
