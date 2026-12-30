using Birko.Data.Patterns.Models;
using Birko.Data.Stores;
using Birko.Configuration;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;

namespace Birko.Data.Patterns.Decorators;

/// <summary>
/// Bulk store wrapper that automatically sets CreatedBy/UpdatedBy from IAuditContext.
/// </summary>
public class AuditBulkStoreWrapper<TStore, T> : AuditStoreWrapper<TStore, T>, IBulkStore<T>
    where TStore : IBulkStore<T>
    where T : Data.Models.AbstractModel, IAuditable
{
    public AuditBulkStoreWrapper(TStore innerStore, IAuditContext auditContext) : base(innerStore, auditContext) { }

    public IEnumerable<T> Read() => _innerStore.Read();

    public IEnumerable<T> Read(Expression<Func<T, bool>>? filter = null, OrderBy<T>? orderBy = null, int? limit = null, int? offset = null)
    {
        return _innerStore.Read(filter, orderBy, limit, offset);
    }

    public void Create(IEnumerable<T> data, StoreDataDelegate<T>? storeDelegate = null)
    {
        var userId = _auditContext.CurrentUserGuid;
        _innerStore.Create(data.Select(item =>
        {
            item.CreatedBy = AuditPrincipalScope.Resolve(item.CreatedBy, userId);
            item.UpdatedBy = AuditPrincipalScope.Resolve(item.UpdatedBy, userId);
            return item;
        }).ToList(), storeDelegate);
    }

    public void Update(IEnumerable<T> data, StoreDataDelegate<T>? storeDelegate = null)
    {
        if (AuditSuppression.IsActive) { _innerStore.Update(data, storeDelegate); return; } // TASK-677
        var userId = _auditContext.CurrentUserGuid;
        _innerStore.Update(data.Select(item =>
        {
            item.UpdatedBy = AuditPrincipalScope.Resolve(item.UpdatedBy, userId);
            return item;
        }).ToList(), storeDelegate);
    }

    public void Update(Expression<Func<T, bool>> filter, Action<T> updateAction)
    {
        ArgumentNullException.ThrowIfNull(updateAction); // SH-L305: refused at the boundary, not as a NullReferenceException inside
        if (AuditSuppression.IsActive) { _innerStore.Update(filter, updateAction); return; } // TASK-677
        var userId = _auditContext.CurrentUserGuid;
        _innerStore.Update(filter, item =>
        {
            // The item is the store's: its UpdatedBy is the stored one, so in AuditPrincipalScope only a value the action
            // itself wrote is the caller's (TASK-187, SH-L308).
            var stored = item.UpdatedBy;
            updateAction(item);
            item.UpdatedBy = AuditPrincipalScope.Resolve(item.UpdatedBy != stored ? item.UpdatedBy : null, userId);
        });
    }

    public void Update(Expression<Func<T, bool>> filter, PropertyUpdate<T> updates)
    {
        ArgumentNullException.ThrowIfNull(updates); // SH-L305: refused at the boundary, not as a NullReferenceException inside
        // TASK-677: a write that is not an edit (NotAnEdit, [NotAuditedField] columns only, a suppression scope).
        if (updates.IsExemptFromStamping) { _innerStore.Update(filter, updates); return; }
        // SH-M322 (TASK-159): stamp a copy; the caller's update is theirs.
        // TASK-187 (SH-L308): inside AuditPrincipalScope an update that sets UpdatedBy itself keeps it.
        if (AuditPrincipalScope.IsActive && updates.Assignments.Any(x => x.PropertyInfo?.Name == nameof(IAuditable.UpdatedBy)))
        { _innerStore.Update(filter, updates); return; }
        updates = updates.Clone().Set(x => x.UpdatedBy, _auditContext.CurrentUserGuid);
        _innerStore.Update(filter, updates);
    }

    public void Delete(IEnumerable<T> data) => _innerStore.Delete(data);
    public void Delete(Expression<Func<T, bool>> filter) => _innerStore.Delete(filter);
}
