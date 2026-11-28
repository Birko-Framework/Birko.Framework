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
            item.CreatedAt = now;
            item.UpdatedAt = now;
            item.PrevUpdatedAt = null;
            return item;
        }).ToList(), storeDelegate, ct);
    }

    public Task UpdateAsync(IEnumerable<T> data, StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
    {
        if (AuditSuppression.IsActive) return _innerStore.UpdateAsync(data, storeDelegate, ct); // TASK-677
        var now = _clock.UtcNow;
        return _innerStore.UpdateAsync(data.Select(item =>
        {
            item.PrevUpdatedAt = item.UpdatedAt;
            item.UpdatedAt = now;
            return item;
        }).ToList(), storeDelegate, ct);
    }

    public Task UpdateAsync(Expression<Func<T, bool>> filter, Action<T> updateAction, CancellationToken ct = default)
    {
        if (AuditSuppression.IsActive) return _innerStore.UpdateAsync(filter, updateAction, ct); // TASK-677
        var now = _clock.UtcNow;
        return _innerStore.UpdateAsync(filter, item =>
        {
            updateAction(item);
            item.PrevUpdatedAt = item.UpdatedAt;
            item.UpdatedAt = now;
        }, ct);
    }

    public Task UpdateAsync(Expression<Func<T, bool>> filter, PropertyUpdate<T> updates, CancellationToken ct = default)
    {
        // TASK-677: a write that is not an edit (NotAnEdit, [NotAuditedField] columns only, a suppression scope).
        if (updates.IsExemptFromStamping) return _innerStore.UpdateAsync(filter, updates, ct);
        // SH-M322 (TASK-159): stamp a copy; the caller's update is theirs.
        updates = updates.Clone().Set(x => x.UpdatedAt, _clock.UtcNow);
        return _innerStore.UpdateAsync(filter, updates, ct);
    }

    public Task DeleteAsync(IEnumerable<T> data, CancellationToken ct = default) => _innerStore.DeleteAsync(data, ct);
    public Task DeleteAsync(Expression<Func<T, bool>> filter, CancellationToken ct = default) => _innerStore.DeleteAsync(filter, ct);
}
