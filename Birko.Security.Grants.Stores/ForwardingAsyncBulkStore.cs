using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.Stores;

namespace Birko.Security.Grants.Stores;

/// <summary>
/// An <see cref="IAsyncBulkStore{T}"/> that forwards every operation to another one (TASK-1042): the base of the grant
/// stores over a store factory, whose interfaces are bulk stores with lookups on top. Every member is virtual, so a
/// test can delay or gate one (the two-instance claim tests do), and a store whose searches see a write only after a
/// refresh (<see cref="IAsyncRefreshableStore"/>, Elasticsearch) is refreshed after each write.
/// </summary>
public abstract class ForwardingAsyncBulkStore<T> : IAsyncBulkStore<T>, IStoreWrapper<T>, IAsyncRefreshableStore
    where T : AbstractModel
{
    protected ForwardingAsyncBulkStore(IAsyncBulkStore<T> inner)
    {
        Inner = inner ?? throw new ArgumentNullException(nameof(inner));
    }

    /// <summary>The store every operation is forwarded to.</summary>
    protected IAsyncBulkStore<T> Inner { get; }

    public TInner? GetInnerStoreAs<TInner>() where TInner : class => Inner as TInner;

    object? IStoreWrapper.GetInnerStore() => Inner;

    public virtual Task RefreshAsync(CancellationToken ct = default)
        => Inner is IAsyncRefreshableStore refreshable ? refreshable.RefreshAsync(ct) : Task.CompletedTask;

    public virtual Task<T?> ReadAsync(Guid guid, CancellationToken ct = default) => ((IAsyncReadStore<T>)Inner).ReadAsync(guid, ct);

    public virtual Task<T?> ReadAsync(Expression<Func<T, bool>>? filter = null, CancellationToken ct = default)
        => ((IAsyncReadStore<T>)Inner).ReadAsync(filter, ct);

    public virtual Task<long> CountAsync(Expression<Func<T, bool>>? filter = null, CancellationToken ct = default) => Inner.CountAsync(filter, ct);

    public virtual Task<IEnumerable<T>> ReadAsync(CancellationToken ct = default) => Inner.ReadAsync(ct);

    public virtual Task<IEnumerable<T>> ReadAsync(Expression<Func<T, bool>>? filter, OrderBy<T>? orderBy = null, int? limit = null,
        int? offset = null, CancellationToken ct = default)
        => Inner.ReadAsync(filter, orderBy, limit, offset, ct);

    public virtual async Task<Guid> CreateAsync(T data, StoreDataDelegate<T>? processDelegate = null, CancellationToken ct = default)
    {
        var id = await Inner.CreateAsync(data, processDelegate, ct).ConfigureAwait(false);
        await RefreshAsync(ct).ConfigureAwait(false);
        return id;
    }

    public virtual async Task CreateAsync(IEnumerable<T> data, StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
    {
        await Inner.CreateAsync(data, storeDelegate, ct).ConfigureAwait(false);
        await RefreshAsync(ct).ConfigureAwait(false);
    }

    public virtual async Task UpdateAsync(T data, StoreDataDelegate<T>? processDelegate = null, CancellationToken ct = default)
    {
        await Inner.UpdateAsync(data, processDelegate, ct).ConfigureAwait(false);
        await RefreshAsync(ct).ConfigureAwait(false);
    }

    public virtual async Task UpdateAsync(IEnumerable<T> data, StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
    {
        await Inner.UpdateAsync(data, storeDelegate, ct).ConfigureAwait(false);
        await RefreshAsync(ct).ConfigureAwait(false);
    }

    public virtual async Task UpdateAsync(Expression<Func<T, bool>> filter, Action<T> updateAction, CancellationToken ct = default)
    {
        await Inner.UpdateAsync(filter, updateAction, ct).ConfigureAwait(false);
        await RefreshAsync(ct).ConfigureAwait(false);
    }

    public virtual async Task UpdateAsync(Expression<Func<T, bool>> filter, PropertyUpdate<T> updates, CancellationToken ct = default)
    {
        await Inner.UpdateAsync(filter, updates, ct).ConfigureAwait(false);
        await RefreshAsync(ct).ConfigureAwait(false);
    }

    public virtual async Task DeleteAsync(T data, CancellationToken ct = default)
    {
        await Inner.DeleteAsync(data, ct).ConfigureAwait(false);
        await RefreshAsync(ct).ConfigureAwait(false);
    }

    public virtual async Task DeleteAsync(IEnumerable<T> data, CancellationToken ct = default)
    {
        await Inner.DeleteAsync(data, ct).ConfigureAwait(false);
        await RefreshAsync(ct).ConfigureAwait(false);
    }

    public virtual async Task DeleteAsync(Expression<Func<T, bool>> filter, CancellationToken ct = default)
    {
        await Inner.DeleteAsync(filter, ct).ConfigureAwait(false);
        await RefreshAsync(ct).ConfigureAwait(false);
    }

    public virtual async Task<Guid> SaveAsync(T data, StoreDataDelegate<T>? processDelegate = null, CancellationToken ct = default)
    {
        var id = await Inner.SaveAsync(data, processDelegate, ct).ConfigureAwait(false);
        await RefreshAsync(ct).ConfigureAwait(false);
        return id;
    }

    public virtual Task InitAsync(CancellationToken ct = default) => Inner.InitAsync(ct);

    public virtual Task DestroyAsync(CancellationToken ct = default) => Inner.DestroyAsync(ct);

    public virtual T CreateInstance() => Inner.CreateInstance();
}
