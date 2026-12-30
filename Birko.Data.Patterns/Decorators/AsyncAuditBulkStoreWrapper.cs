using Birko.Data.Patterns.Models;
using Birko.Data.Stores;
using Birko.Configuration;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;

namespace Birko.Data.Patterns.Decorators;

/// <summary>
/// Async bulk store wrapper that automatically sets CreatedBy/UpdatedBy from IAuditContext.
/// </summary>
public class AsyncAuditBulkStoreWrapper<TStore, T> : AsyncAuditStoreWrapper<TStore, T>, IAsyncBulkStore<T>, IAsyncAggregatableStore<T>
    where TStore : IAsyncBulkStore<T>
    where T : Data.Models.AbstractModel, IAuditable
{
    /// <summary>Forwards aggregation: this decorator does not scope reads (TASK-631).</summary>
    public Task<IReadOnlyList<AggregateResult>> AggregateAsync(AggregateQuery<T> query, CancellationToken ct = default)
        => StoreChain.AggregateThrough(_innerStore, query, ct);

    public AsyncAuditBulkStoreWrapper(TStore innerStore, IAuditContext auditContext) : base(innerStore, auditContext) { }

    public Task<IEnumerable<T>> ReadAsync(CancellationToken ct = default) => _innerStore.ReadAsync(ct);

    public Task<IEnumerable<T>> ReadAsync(Expression<Func<T, bool>>? filter, OrderBy<T>? orderBy = null, int? limit = null, int? offset = null, CancellationToken ct = default)
    {
        return _innerStore.ReadAsync(filter, orderBy, limit, offset, ct);
    }

    public Task CreateAsync(IEnumerable<T> data, StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
    {
        var userId = _auditContext.CurrentUserGuid;
        return _innerStore.CreateAsync(data.Select(item =>
        {
            item.CreatedBy = AuditPrincipalScope.Resolve(item.CreatedBy, userId);
            item.UpdatedBy = AuditPrincipalScope.Resolve(item.UpdatedBy, userId);
            return item;
        }).ToList(), storeDelegate, ct);
    }

    public Task UpdateAsync(IEnumerable<T> data, StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
    {
        if (AuditSuppression.IsActive) return _innerStore.UpdateAsync(data, storeDelegate, ct); // TASK-677
        var userId = _auditContext.CurrentUserGuid;
        return _innerStore.UpdateAsync(data.Select(item =>
        {
            item.UpdatedBy = AuditPrincipalScope.Resolve(item.UpdatedBy, userId);
            return item;
        }).ToList(), storeDelegate, ct);
    }

    public Task UpdateAsync(Expression<Func<T, bool>> filter, Action<T> updateAction, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(updateAction); // SH-L305: refused at the boundary, not as a NullReferenceException inside
        if (AuditSuppression.IsActive) return _innerStore.UpdateAsync(filter, updateAction, ct); // TASK-677
        var userId = _auditContext.CurrentUserGuid;
        return _innerStore.UpdateAsync(filter, item =>
        {
            // The item is the store's: its UpdatedBy is the stored one, so in AuditPrincipalScope only a value the action
            // itself wrote is the caller's (TASK-187, SH-L308).
            var stored = item.UpdatedBy;
            updateAction(item);
            item.UpdatedBy = AuditPrincipalScope.Resolve(item.UpdatedBy != stored ? item.UpdatedBy : null, userId);
        }, ct);
    }

    public Task UpdateAsync(Expression<Func<T, bool>> filter, PropertyUpdate<T> updates, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(updates); // SH-L305: refused at the boundary, not as a NullReferenceException inside
        // TASK-677: a write that is not an edit (NotAnEdit, [NotAuditedField] columns only, a suppression scope).
        if (updates.IsExemptFromStamping) return _innerStore.UpdateAsync(filter, updates, ct);
        // SH-M322 (TASK-159): stamp a copy; the caller's update is theirs.
        // TASK-187 (SH-L308): inside AuditPrincipalScope an update that sets UpdatedBy itself keeps it.
        if (AuditPrincipalScope.IsActive && updates.Assignments.Any(x => x.PropertyInfo?.Name == nameof(IAuditable.UpdatedBy)))
            return _innerStore.UpdateAsync(filter, updates, ct);
        updates = updates.Clone().Set(x => x.UpdatedBy, _auditContext.CurrentUserGuid);
        return _innerStore.UpdateAsync(filter, updates, ct);
    }

    public Task DeleteAsync(IEnumerable<T> data, CancellationToken ct = default) => _innerStore.DeleteAsync(data, ct);
    public Task DeleteAsync(Expression<Func<T, bool>> filter, CancellationToken ct = default) => _innerStore.DeleteAsync(filter, ct);
}
