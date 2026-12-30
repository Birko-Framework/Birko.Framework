using Birko.Data.Patterns.Models;
using Birko.Data.Stores;
using Birko.Configuration;
using System;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;

namespace Birko.Data.Patterns.Decorators;

/// <summary>
/// Async store wrapper that automatically sets CreatedBy/UpdatedBy from IAuditContext.
/// </summary>
public class AsyncAuditStoreWrapper<TStore, T> : IAsyncStore<T>, IStoreWrapper<T>
    where TStore : IAsyncStore<T>
    where T : Data.Models.AbstractModel, IAuditable
{
    protected readonly TStore _innerStore;
    protected readonly IAuditContext _auditContext;

    public AsyncAuditStoreWrapper(TStore innerStore, IAuditContext auditContext)
    {
        _innerStore = innerStore ?? throw new ArgumentNullException(nameof(innerStore));
        _auditContext = auditContext ?? throw new ArgumentNullException(nameof(auditContext));
    }

    public Task<T?> ReadAsync(Guid guid, CancellationToken ct = default) => _innerStore.ReadAsync(guid, ct);
    public Task<T?> ReadAsync(Expression<Func<T, bool>>? filter = null, CancellationToken ct = default) => _innerStore.ReadAsync(filter, ct);
    public Task<long> CountAsync(Expression<Func<T, bool>>? filter = null, CancellationToken ct = default) => _innerStore.CountAsync(filter, ct);

    public Task<Guid> CreateAsync(T data, StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
    {
        data.CreatedBy = AuditPrincipalScope.Resolve(data.CreatedBy, _auditContext.CurrentUserGuid);
        data.UpdatedBy = AuditPrincipalScope.Resolve(data.UpdatedBy, _auditContext.CurrentUserGuid);
        return _innerStore.CreateAsync(data, storeDelegate, ct);
    }

    public Task UpdateAsync(T data, StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
    {
        if (!AuditSuppression.IsActive) data.UpdatedBy = AuditPrincipalScope.Resolve(data.UpdatedBy, _auditContext.CurrentUserGuid); // TASK-677
        return _innerStore.UpdateAsync(data, storeDelegate, ct);
    }

    public Task DeleteAsync(T data, CancellationToken ct = default) => _innerStore.DeleteAsync(data, ct);

    public async Task<Guid> SaveAsync(T data, StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
    {
        // TASK-555: the create-or-update decision has one producer; an unstored Guid is created, not lost.
        return await StoreSave.SaveAsync(data, storeDelegate, CreateAsync, UpdateAsync, ct).ConfigureAwait(false);
    }

    public Task InitAsync(CancellationToken ct = default) => _innerStore.InitAsync(ct);
    public Task DestroyAsync(CancellationToken ct = default) => _innerStore.DestroyAsync(ct);
    public T CreateInstance() => _innerStore.CreateInstance();

    object? IStoreWrapper.GetInnerStore() => _innerStore;
    public TInner? GetInnerStoreAs<TInner>() where TInner : class => _innerStore as TInner;
}
