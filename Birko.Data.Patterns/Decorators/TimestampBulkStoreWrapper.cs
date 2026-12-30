using Birko.Data.Models;
using Birko.Data.Stores;
using Birko.Configuration;
using Birko.Time;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;

namespace Birko.Data.Patterns.Decorators;

/// <summary>
/// Bulk store wrapper that automatically sets CreatedAt/UpdatedAt/PrevUpdatedAt timestamps.
/// </summary>
public class TimestampBulkStoreWrapper<TStore, T> : TimestampStoreWrapper<TStore, T>, IBulkStore<T>
    where TStore : IBulkStore<T>
    where T : AbstractModel, ITimestamped
{
    public TimestampBulkStoreWrapper(TStore innerStore, IDateTimeProvider clock) : base(innerStore, clock) { }

    public IEnumerable<T> Read() => _innerStore.Read();

    public IEnumerable<T> Read(Expression<Func<T, bool>>? filter = null, OrderBy<T>? orderBy = null, int? limit = null, int? offset = null)
    {
        return _innerStore.Read(filter, orderBy, limit, offset);
    }

    public void Create(IEnumerable<T> data, StoreDataDelegate<T>? storeDelegate = null)
    {
        var now = _clock.UtcNow;
        _innerStore.Create(data.Select(item =>
        {
            TimestampStamp.OnCreate(item, now);
            return item;
        }).ToList(), storeDelegate);
    }

    public void Update(IEnumerable<T> data, StoreDataDelegate<T>? storeDelegate = null)
    {
        if (AuditSuppression.IsActive) { _innerStore.Update(data, storeDelegate); return; } // TASK-677
        var now = _clock.UtcNow;
        var items = data.ToList();
        var stored = StoredUpdatedAt(items);
        foreach (var item in items)
            TimestampStamp.OnUpdate(item, item.Guid is Guid id && stored.TryGetValue(id, out var at) ? at : null, now);
        _innerStore.Update(items, storeDelegate);
    }

    /// <summary>SH-L300: the stored UpdatedAt of every entity in one read.</summary>
    private Dictionary<Guid, DateTime> StoredUpdatedAt(List<T> items)
    {
        var ids = items.Where(x => x?.Guid != null).Select(x => x.Guid).ToList();
        return ids.Count == 0
            ? new Dictionary<Guid, DateTime>()
            : _innerStore.Read(x => ids.Contains(x.Guid), null, null, null).Where(x => x.Guid != null).ToDictionary(x => x.Guid!.Value, x => x.UpdatedAt);
    }

    public void Update(Expression<Func<T, bool>> filter, Action<T> updateAction)
    {
        ArgumentNullException.ThrowIfNull(updateAction); // SH-L305: refused at the boundary, not as a NullReferenceException inside
        if (AuditSuppression.IsActive) { _innerStore.Update(filter, updateAction); return; } // TASK-677
        var now = _clock.UtcNow;
        _innerStore.Update(filter, item =>
        {
            var stored = item.UpdatedAt; // the item is the store's, read before the action can change it (SH-L300)
            updateAction(item);
            TimestampStamp.OnUpdate(item, stored, now);
        });
    }

    public void Update(Expression<Func<T, bool>> filter, PropertyUpdate<T> updates)
    {
        ArgumentNullException.ThrowIfNull(updates); // SH-L305: refused at the boundary, not as a NullReferenceException inside
        // TASK-677: a write that is not an edit (NotAnEdit, [NotAuditedField] columns only, a suppression scope).
        if (updates.IsExemptFromStamping) { _innerStore.Update(filter, updates); return; }
        // SH-M322 (TASK-159): stamp a copy; the caller's update is theirs.
        updates = updates.Clone().Set(x => x.UpdatedAt, _clock.UtcNow);
        _innerStore.Update(filter, updates);
    }

    public void Delete(IEnumerable<T> data) => _innerStore.Delete(data);
    public void Delete(Expression<Func<T, bool>> filter) => _innerStore.Delete(filter);
}
