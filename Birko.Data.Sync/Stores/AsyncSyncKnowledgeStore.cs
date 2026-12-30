using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Birko.Data.Stores;
using Birko.Data.Sync.Models;

namespace Birko.Data.Sync.Stores;

/// <summary>
/// Sync knowledge over any backend (TASK-1041, the user's decision): an <see cref="IAsyncSyncKnowledgeItemStore{T}"/> that
/// forwards every store operation to the <see cref="IAsyncBulkStore{T}"/> of <see cref="SyncKnowledgeItem"/> a backend's
/// <see cref="IStoreFactory"/> gives (or any such store), and adds the knowledge operations on top. It replaced the seven
/// <c>Birko.Data.Sync.&lt;backend&gt;</c> packages, which held this logic over seven store types.
/// </summary>
/// <remarks>
/// <para>
/// Last sync time is derived from the rows: <see cref="GetLastSyncTimeAsync"/> is the latest <c>LastSyncedAt</c> in the
/// scope, and <see cref="SetLastSyncTimeAsync"/> stamps every row in the scope and returns null when there is none, so a
/// caller can tell a persisted stamp from a discarded one (CR-L220, TASK-157). The rows are read whole before any write,
/// and written back in one bulk update (SH-M068).
/// </para>
/// <para>
/// A store whose searches see a write only after a refresh (<see cref="IAsyncRefreshableStore"/>, Elasticsearch) is
/// refreshed after each write made through this store, so a scope read right after a sync's writes sees them.
/// </para>
/// </remarks>
public class AsyncSyncKnowledgeStore : IAsyncSyncKnowledgeItemStore<SyncKnowledgeItem>, IStoreWrapper<SyncKnowledgeItem>, IAsyncRefreshableStore
{
    private readonly IAsyncBulkStore<SyncKnowledgeItem> _store;

    /// <summary>The knowledge store over a backend's store factory.</summary>
    public AsyncSyncKnowledgeStore(IStoreFactory factory)
        : this((factory ?? throw new ArgumentNullException(nameof(factory))).GetAsyncStore<SyncKnowledgeItem>())
    {
    }

    /// <summary>The knowledge store over a store the caller built.</summary>
    public AsyncSyncKnowledgeStore(IAsyncBulkStore<SyncKnowledgeItem> store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
    }

    /// <summary>The store underneath.</summary>
    public IAsyncBulkStore<SyncKnowledgeItem> Store => _store;

    public TInner? GetInnerStoreAs<TInner>() where TInner : class => _store as TInner;

    object? IStoreWrapper.GetInnerStore() => _store;

    // ---- knowledge ------------------------------------------------------------------------------------------------

    public async Task<DateTime?> GetLastSyncTimeAsync(string scope, CancellationToken cancellationToken)
    {
        // TASK-177, SH-L067: read once; Any() then Max() enumerated a lazy result twice, running the query twice.
        var items = (await _store.ReadAsync(x => x.Scope == scope, ct: cancellationToken).ConfigureAwait(false))?.ToList();
        return items is { Count: > 0 } ? items.Max(x => (DateTime?)x.LastSyncedAt) : null;
    }

    public async Task<DateTime?> SetLastSyncTimeAsync(string scope, DateTime? lastSyncTime, CancellationToken cancellationToken)
    {
        if (lastSyncTime == null) return null;
        var items = (await _store.ReadAsync(x => x.Scope == scope, ct: cancellationToken).ConfigureAwait(false)).ToList();
        if (items.Count == 0)
        {
            return null;
        }
        foreach (var item in items)
        {
            item.LastSyncedAt = lastSyncTime.Value;
        }
        await _store.UpdateAsync(items, ct: cancellationToken).ConfigureAwait(false);
        await RefreshAsync(cancellationToken).ConfigureAwait(false);
        return lastSyncTime;
    }

    public SyncKnowledgeItem CreateKnowledgeItem(Guid guid, string? localItemHash, string? remoteItemHash, SyncOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return new SyncKnowledgeItem
        {
            Guid = Guid.NewGuid(),
            EntityGuid = guid,
            Scope = options.Scope,
            LastSyncedAt = DateTime.UtcNow,
            LocalVersion = localItemHash,
            RemoteVersion = remoteItemHash,
            IsLocalDeleted = string.IsNullOrEmpty(localItemHash),
            IsRemoteDeleted = string.IsNullOrEmpty(remoteItemHash),
        };
    }

    public Task RefreshAsync(CancellationToken ct = default)
        => _store is IAsyncRefreshableStore refreshable ? refreshable.RefreshAsync(ct) : Task.CompletedTask;

    // ---- the store, forwarded ------------------------------------------------------------------------------------

    public Task<SyncKnowledgeItem?> ReadAsync(Guid guid, CancellationToken ct = default)
        => ((IAsyncReadStore<SyncKnowledgeItem>)_store).ReadAsync(guid, ct);

    public Task<SyncKnowledgeItem?> ReadAsync(Expression<Func<SyncKnowledgeItem, bool>>? filter = null, CancellationToken ct = default)
        => ((IAsyncReadStore<SyncKnowledgeItem>)_store).ReadAsync(filter, ct);

    public Task<long> CountAsync(Expression<Func<SyncKnowledgeItem, bool>>? filter = null, CancellationToken ct = default)
        => _store.CountAsync(filter, ct);

    public Task<IEnumerable<SyncKnowledgeItem>> ReadAsync(CancellationToken ct = default) => _store.ReadAsync(ct);

    public Task<IEnumerable<SyncKnowledgeItem>> ReadAsync(Expression<Func<SyncKnowledgeItem, bool>>? filter, OrderBy<SyncKnowledgeItem>? orderBy = null,
        int? limit = null, int? offset = null, CancellationToken ct = default)
        => _store.ReadAsync(filter, orderBy, limit, offset, ct);

    public async Task<Guid> CreateAsync(SyncKnowledgeItem data, StoreDataDelegate<SyncKnowledgeItem>? storeDelegate = null, CancellationToken ct = default)
    {
        var id = await _store.CreateAsync(data, storeDelegate, ct).ConfigureAwait(false);
        await RefreshAsync(ct).ConfigureAwait(false);
        return id;
    }

    public async Task CreateAsync(IEnumerable<SyncKnowledgeItem> data, StoreDataDelegate<SyncKnowledgeItem>? storeDelegate = null, CancellationToken ct = default)
    {
        await _store.CreateAsync(data, storeDelegate, ct).ConfigureAwait(false);
        await RefreshAsync(ct).ConfigureAwait(false);
    }

    public async Task UpdateAsync(SyncKnowledgeItem data, StoreDataDelegate<SyncKnowledgeItem>? storeDelegate = null, CancellationToken ct = default)
    {
        await _store.UpdateAsync(data, storeDelegate, ct).ConfigureAwait(false);
        await RefreshAsync(ct).ConfigureAwait(false);
    }

    public async Task UpdateAsync(IEnumerable<SyncKnowledgeItem> data, StoreDataDelegate<SyncKnowledgeItem>? storeDelegate = null, CancellationToken ct = default)
    {
        await _store.UpdateAsync(data, storeDelegate, ct).ConfigureAwait(false);
        await RefreshAsync(ct).ConfigureAwait(false);
    }

    public async Task UpdateAsync(Expression<Func<SyncKnowledgeItem, bool>> filter, Action<SyncKnowledgeItem> updateAction, CancellationToken ct = default)
    {
        await _store.UpdateAsync(filter, updateAction, ct).ConfigureAwait(false);
        await RefreshAsync(ct).ConfigureAwait(false);
    }

    public async Task UpdateAsync(Expression<Func<SyncKnowledgeItem, bool>> filter, PropertyUpdate<SyncKnowledgeItem> updates, CancellationToken ct = default)
    {
        await _store.UpdateAsync(filter, updates, ct).ConfigureAwait(false);
        await RefreshAsync(ct).ConfigureAwait(false);
    }

    public async Task DeleteAsync(SyncKnowledgeItem data, CancellationToken ct = default)
    {
        await _store.DeleteAsync(data, ct).ConfigureAwait(false);
        await RefreshAsync(ct).ConfigureAwait(false);
    }

    public async Task DeleteAsync(IEnumerable<SyncKnowledgeItem> data, CancellationToken ct = default)
    {
        await _store.DeleteAsync(data, ct).ConfigureAwait(false);
        await RefreshAsync(ct).ConfigureAwait(false);
    }

    public async Task DeleteAsync(Expression<Func<SyncKnowledgeItem, bool>> filter, CancellationToken ct = default)
    {
        await _store.DeleteAsync(filter, ct).ConfigureAwait(false);
        await RefreshAsync(ct).ConfigureAwait(false);
    }

    public async Task<Guid> SaveAsync(SyncKnowledgeItem data, StoreDataDelegate<SyncKnowledgeItem>? storeDelegate = null, CancellationToken ct = default)
    {
        var id = await _store.SaveAsync(data, storeDelegate, ct).ConfigureAwait(false);
        await RefreshAsync(ct).ConfigureAwait(false);
        return id;
    }

    public Task InitAsync(CancellationToken ct = default) => _store.InitAsync(ct);

    public Task DestroyAsync(CancellationToken ct = default) => _store.DestroyAsync(ct);

    public SyncKnowledgeItem CreateInstance() => _store.CreateInstance();
}
