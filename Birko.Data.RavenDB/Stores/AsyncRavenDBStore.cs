using Birko.Data.Models;
using Birko.Data.Stores;
using ISettings = Birko.Configuration.ISettings;
using Raven.Client.Documents;
using Raven.Client.Documents.Indexes;
using Raven.Client.Documents.Linq;
using Raven.Client.Documents.Operations.Indexes;
using Raven.Client.ServerWide;
using Raven.Client.ServerWide.Operations;
using System;
using Birko.Data.Exceptions;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;

namespace Birko.Data.RavenDB.Stores;

/// <summary>
/// Async RavenDB implementation of IAsyncBulkStore with bulk operations.
/// </summary>
public class AsyncRavenDBStore<T>
    : AbstractAsyncBulkStore<T>
    , ISettingsStore<Settings>, ISettingsStore<Birko.Configuration.ISettings>
    , IAsyncTransactionalStore<T, Raven.Client.Documents.Session.IAsyncDocumentSession>
    , IAsyncAggregatableStore<T>
    , IAsyncRealtimeReadStore<T>
    , IRavenConnectedStore
    , IAsyncConditionalUpdateStore<T>
    , IDisposable
    where T : AbstractModel
{
    private IDocumentStore? _documentStore;
    protected Settings? _settings;
    // True when this store created the _documentStore (connection-string ctor or Settings.CreateDocumentStore)
    // and is therefore responsible for disposing it. An externally-supplied store is not owned.
    private bool _ownsStore;
    private bool _disposed;

    /// <summary>
    /// Get the underlying RavenDB document store.
    /// </summary>
    public IDocumentStore? DocumentStore => _documentStore;

    /// <inheritdoc />
    public Raven.Client.Documents.Session.IAsyncDocumentSession? TransactionContext { get; private set; }

    /// <summary>
    /// TASK-700: the session this store's operations run in: its own <see cref="TransactionContext"/>, else the session
    /// its flow publishes for this database (<see cref="Data.Stores.AmbientSession{TSession}"/>), which a
    /// <c>RavenDbUnitOfWork</c> or a localized write boundary publishes. Null outside any: each operation then opens and
    /// saves a session of its own.
    /// </summary>
    private Raven.Client.Documents.Session.IAsyncDocumentSession? Session
        => TransactionContext ?? Data.Stores.AmbientSession<Raven.Client.Documents.Session.IAsyncDocumentSession>.Find(AmbientKey);

    /// <inheritdoc />
    public string? AmbientKey => RavenAmbientKey.Of(_documentStore);

    /// <inheritdoc />
    object? IRavenConnectedStore.GivenSession => TransactionContext;

    /// <inheritdoc />
    public void SetTransactionContext(Raven.Client.Documents.Session.IAsyncDocumentSession? context)
    {
        TransactionContext = context;
    }

    /// <summary>
    /// Initializes a new instance of the AsyncRavenDBStore class.
    /// </summary>
    public AsyncRavenDBStore()
    {
    }

    /// <summary>
    /// Initializes a new instance with a connection string.
    /// </summary>
    /// <param name="connectionString">The RavenDB server URL.</param>
    /// <param name="databaseName">The database name.</param>
    public AsyncRavenDBStore(string connectionString, string? databaseName = null)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException("Connection string cannot be empty", nameof(connectionString));
        }

        _documentStore = new DocumentStore
        {
            Urls = new[] { connectionString },
            Database = databaseName
        };

        _documentStore.Initialize();
        _ownsStore = true;
    }

    /// <summary>
    /// Initializes a new instance with an existing document store.
    /// The store is externally owned and will not be disposed by this class.
    /// </summary>
    /// <param name="documentStore">The RavenDB document store.</param>
    public AsyncRavenDBStore(IDocumentStore documentStore)
    {
        _documentStore = documentStore ?? throw new ArgumentNullException(nameof(documentStore));
    }

    #region Settings and Initialization

    /// <summary>
    /// Sets the connection settings.
    /// </summary>
    /// <param name="settings">The RavenDB settings to use.</param>
    public virtual void SetSettings(Settings settings)
    {
        SetSettings((ISettings)settings);
    }

    /// <summary>
    /// Sets the connection settings via the ISettings interface.
    /// </summary>
    /// <param name="settings">The settings to use.</param>
    public virtual void SetSettings(ISettings settings)
    {
        if (settings is Settings ravenSettings)
        {
            _settings = ravenSettings;
            ReplaceDocumentStore(ravenSettings.CreateDocumentStore());
        }
        else if (settings is Birko.Configuration.RemoteSettings remote)
        {
            _settings = new Settings();
            _settings.LoadFrom(remote);
            ReplaceDocumentStore(_settings.CreateDocumentStore());
        }
    }

    /// <summary>
    /// Swaps in a newly-created (owned) document store, disposing the previously-owned one first so a
    /// repeated SetSettings does not leak the store created by the prior call.
    /// </summary>
    private void ReplaceDocumentStore(IDocumentStore newStore)
    {
        var previous = _ownsStore ? _documentStore : null;
        _documentStore = newStore;
        _ownsStore = true;
        if (!ReferenceEquals(previous, newStore))
        {
            previous?.Dispose();
        }
    }

    /// <inheritdoc />
    protected override async Task InitCoreAsync(CancellationToken ct = default)
    {
        // TASK-812: every public operation passes through Init first, so a store that was never configured refuses here (reads too: an empty answer from a store that cannot look is a false one), as the SQL stores do (TASK-170).
        if (_documentStore == null)
            throw new InvalidOperationException(
                $"{GetType().Name} has no RavenDB document store: call SetSettings with the store's settings first.");
        // TASK-1005: the async walk, which holds no thread while it waits and honours the token.
        var dbName = _documentStore.Database;
        if (!string.IsNullOrEmpty(dbName))
            await RavenDatabaseBootstrap.EnsureReadyAsync(_documentStore, dbName, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    protected override async Task DestroyCoreAsync(CancellationToken ct = default)
    {
        var dbName = _documentStore?.Database;
        if (!string.IsNullOrEmpty(dbName))
        {
            await _documentStore!.Maintenance.Server.SendAsync(
                new DeleteDatabasesOperation(dbName, hardDelete: true),
                ct
            );
        }
    }

    #endregion

    #region Core CRUD Operations - Single Item

    /// <summary>
    /// The RavenDB document id for a canonical entity <see cref="Guid"/>.
    /// </summary>
    /// <remarks>
    /// TASK-241. Every write, read, update and delete in this class goes through here, so the id the
    /// writer creates and the id the reader asks for cannot disagree. See <see cref="RavenDocumentId"/>
    /// for what went wrong when they did.
    /// </remarks>
    private string IdOf(Guid guid) => RavenDocumentId.For(_documentStore!, typeof(T), guid);

    /// <inheritdoc />
    protected override async Task<Guid> CreateCoreAsync(T data, StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
    {
        if (_documentStore == null || data == null)
        {
            return Guid.Empty;
        }

        data.EnsureGuid();
        data = StoreDelegates.Apply(storeDelegate, data);

        // TASK-567: an empty change vector means "this id must not exist yet", so an id already stored is a
        // ConcurrencyException at SaveChanges instead of the silent overwrite Store does without one.
        if (Session != null)
        {
            // Inside a unit of work (a cluster-wide transaction) RavenDB refuses an explicit change vector, and its
            // atomic guards only cover documents a cluster transaction created: measured on 7.2.6, a stored id written
            // by an ordinary create was silently overwritten at commit. So the id is checked in the session first. A
            // concurrent writer between the check and the commit is not covered (TASK-567).
            if (await Session.Advanced.ExistsAsync(IdOf(data.Guid.Value), ct)) throw DuplicateCreateRefusal(null);
            await Session.StoreAsync(data, IdOf(data.Guid.Value), ct);
            return data.Guid.Value;
        }

        using var session = RavenIndexWait.Apply(_documentStore.OpenAsyncSession());
        await session.StoreAsync(data, string.Empty, IdOf(data.Guid.Value), ct);
        try
        {
            await RavenIndexWait.SaveChangesAsync(session, IndexedCollection, ct).ConfigureAwait(false);
        }
        catch (Raven.Client.Exceptions.ConcurrencyException ex)
        {
            throw DuplicateCreateRefusal(ex);
        }

        return data.Guid.Value;
    }

    /// <summary>The <c>StoreException</c> every provider throws for a create of a stored key (TASK-567).</summary>
    private static Birko.Data.Exceptions.StoreException DuplicateCreateRefusal(Exception? ex)
        => Birko.Data.Exceptions.StoreException.DuplicateCreate(typeof(T), ex); // TASK-632: the one factory, the one subclass

    /// <summary>Documents per session in a bulk create; see <c>RavenDBStore.CreateChunkSize</c> (TASK-567).</summary>
    private const int CreateChunkSize = 512;

    /// <summary>
    /// TASK-698: a load by document id is ACID, unlike a query, which reads an index that may not have caught up with a
    /// write. The translation upsert re-reads through this after a refusal.
    /// </summary>
    public Task<T?> ReadRealtimeAsync(Guid guid, CancellationToken ct = default) => ReadAsync(guid, ct);

    /// <inheritdoc />
    public override async Task<T?> ReadAsync(Guid guid, CancellationToken ct = default)
    {
        // Run the lazy-init + cancellation gate the base public wrappers provide before the
        // load-by-id fast path, so a Read as the first operation still creates the database and an
        // already-cancelled token is observed (CR-H077).
        await EnsureInitializedAsync(ct);
        if (_documentStore == null || guid == Guid.Empty)
        {
            return null;
        }

        if (Session != null)
        {
            return await Session.LoadAsync<T>(IdOf(guid), ct);
        }

        using var session = RavenIndexWait.Apply(_documentStore.OpenAsyncSession());
        return await session.LoadAsync<T>(IdOf(guid), ct);
    }

    /// <inheritdoc />
    protected override async Task<T?> ReadCoreAsync(Expression<Func<T, bool>>? filter = null, CancellationToken ct = default)
    {
        filter = Expressions.RavenFilterRewriter.Rewrite(filter);   // TASK-221 — see above
        if (_documentStore == null)
        {
            return null;
        }
        if (Expressions.RavenFilterRewriter.MatchesNothing(filter)) return null;   // TASK-867

        if (Session != null)
        {
            if (filter != null)
            {
                return await RavenQueryRetry.RunAsync(() => Expressions.RavenFilterRewriter.Apply(Session.Query<T>(), filter).FirstOrDefaultAsync(ct));
            }
            return await RavenQueryRetry.RunAsync(() => Session.Query<T>().FirstOrDefaultAsync(ct));
        }

        using var session = RavenIndexWait.Apply(_documentStore.OpenAsyncSession());

        if (filter != null)
        {
            return await RavenQueryRetry.RunAsync(() => Expressions.RavenFilterRewriter.Apply(session.Query<T>(), filter).FirstOrDefaultAsync(ct));
        }

        return await RavenQueryRetry.RunAsync(() => session.Query<T>().FirstOrDefaultAsync(ct));
    }

    /// <inheritdoc />
    protected override async Task UpdateCoreAsync(T data, StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
    {
        if (_documentStore == null || data == null)
        {
            return;
        }
        // SH-M306 (TASK-555): Update stored the document whether or not it existed — an update of a missing entity
        // silently CREATED it. The load this method always did is the existence check; a miss now throws.
        if (data.Guid == null || data.Guid == Guid.Empty)
        {
            throw new EntityNotFoundException(typeof(T), data.Guid);
        }

        data = StoreDelegates.Apply(storeDelegate, data);

        if (Session != null)
        {
            var existing = await Session.LoadAsync<T>(IdOf(data.Guid.Value), ct)
                ?? throw new EntityNotFoundException(typeof(T), data.Guid);
            // TASK-702: onto the tracked document, which keeps the cluster guard index its load brought.
            RavenTrackedCopy.Into(data, existing);
            return;
        }

        using var session = RavenIndexWait.Apply(_documentStore.OpenAsyncSession());
        var existingItem = await session.LoadAsync<T>(IdOf(data.Guid.Value), ct)
            ?? throw new EntityNotFoundException(typeof(T), data.Guid);
        // TASK-702: onto the tracked document, which keeps the cluster guard index its load brought.
        RavenTrackedCopy.Into(data, existingItem);
        await RavenIndexWait.SaveChangesAsync(session, IndexedCollection, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Conflicts <see cref="UpdateIfAsync"/> absorbs before it reports <see cref="StoreConcurrencyException"/>. Each one
    /// means another writer changed the document, so the condition is evaluated again on what it wrote.
    /// </summary>
    public const int MaxConditionalUpdateAttempts = 16;

    /// <summary>
    /// A compare-and-set on one document (TASK-665): loads it by id — never from an index, which may be stale — applies
    /// <paramref name="update"/> only when <paramref name="condition"/> holds for the stored document, and saves with
    /// optimistic concurrency (its change vector), so a write by anyone in between is a conflict, not overwritten. On a
    /// conflict the document is loaded again and the condition asked again.
    /// </summary>
    /// <returns>The document as written, or <c>null</c> when it is missing or the condition does not hold.</returns>
    /// <exception cref="StoreConcurrencyException">The document kept changing for <see cref="MaxConditionalUpdateAttempts"/> loads.</exception>
    /// <remarks>
    /// TASK-1096 (the user's decision): inside a unit of work the condition is asked now, on the document loaded in the unit
    /// of work's session, and the update is saved at its commit. A plain session stores it with the change vector it was
    /// loaded with, so a write by anyone in between fails the commit (<c>ConcurrencyException</c>). A cluster-wide session
    /// (<c>RavenDbUnitOfWork</c>'s) refuses an explicit change vector, so there the cluster-wide atomic guard decides: a
    /// cluster-wide write in between fails the commit (<c>ClusterTransactionConcurrencyException</c>), but a <b>plain</b> write
    /// in between is overwritten (measured) — the guard is partial. Inside a unit of work two callers can both get the entity
    /// back; at most one commit succeeds against a cluster-wide writer.
    /// </remarks>
    public virtual async Task<T?> UpdateIfAsync(Guid guid, Func<T, bool> condition, Action<T> update, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(condition);
        ArgumentNullException.ThrowIfNull(update);
        await EnsureInitializedAsync(ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if (_documentStore == null || guid == Guid.Empty) return null;
        if (Session is { } unitSession)
        {
            if (!Data.Stores.DeferredDecision.IsAllowed)
                throw new InvalidOperationException(
                    "UpdateIfAsync decides and writes at once; this unit of work's session writes only at its commit, so it cannot run inside one "
                    + "unless the caller allows a decision enforced at commit (DeferredDecision.Allow) — never for a claim the "
                    + "caller acts on at once.");
            return await UpdateIfInSessionAsync(unitSession, guid, condition, update, ct).ConfigureAwait(false);
        }

        for (var attempt = 1; attempt <= MaxConditionalUpdateAttempts; attempt++)
        {
            using var session = RavenIndexWait.Apply(_documentStore.OpenAsyncSession());
            session.Advanced.UseOptimisticConcurrency = true;
            var item = await session.LoadAsync<T>(IdOf(guid), ct).ConfigureAwait(false);
            if (item == null || !condition(item)) return null;
            update(item);
            try
            {
                await RavenIndexWait.SaveChangesAsync(session, IndexedCollection, ct).ConfigureAwait(false);
                return item;
            }
            catch (Raven.Client.Exceptions.ConcurrencyException)
            {
                // Another writer got there first: load what it wrote and ask the condition again.
            }
        }

        throw new StoreConcurrencyException(
            $"Document {guid} of {typeof(T).Name} changed under {MaxConditionalUpdateAttempts} consecutive conditional updates.",
            applied: 0, conflicts: MaxConditionalUpdateAttempts);
    }

    /// <summary>TASK-1096: the conditional update inside a unit of work's session — decided now, enforced at its commit.</summary>
    private async Task<T?> UpdateIfInSessionAsync(Raven.Client.Documents.Session.IAsyncDocumentSession session, Guid guid,
        Func<T, bool> condition, Action<T> update, CancellationToken ct)
    {
        var id = IdOf(guid);
        var item = await session.LoadAsync<T>(id, ct).ConfigureAwait(false);
        if (item == null) return null;
        // TASK-1096's merge gate: a copy this session already changed is not what is stored, and deciding on it would judge
        // unsaved state — refused, as Cosmos DB refuses its batch's own item. An unchanged loaded copy is the stored state as
        // of that load, which the commit checks against.
        if (session.Advanced.HasChanged(item))
            throw new InvalidOperationException(
                $"Document {id} is already changed in this unit of work; a conditional update decides on the stored document. "
                + "Decide before changing it, or in a new unit of work.");
        if (!condition(item)) return null;
        var changeVector = session.Advanced.GetChangeVectorFor(item);
        try
        {
            update(item);
        }
        catch
        {
            // The session tracks this document: a callback that threw partway must not leave its half-change for the commit
            // to save (outside a unit of work the throwaway session is simply dropped). Evicted, the commit does not write it.
            session.Advanced.Evict(item);
            throw;
        }
        // An update that changes nothing would send no write at commit, so nothing would check the decision; the stamp makes
        // the commit write the document, and with it check the change vector or the atomic guard.
        session.Advanced.GetMetadataFor(item)["@birko-conditional"] = Guid.NewGuid().ToString("N");
        var clusterWide = session is Raven.Client.Documents.Session.InMemoryDocumentSessionOperations operations
            && operations.TransactionMode == Raven.Client.Documents.Session.TransactionMode.ClusterWide;
        // A plain session pins the version read; a cluster-wide one refuses that, and its atomic guard decides instead.
        if (!clusterWide)
            await session.StoreAsync(item, changeVector, id, ct).ConfigureAwait(false);
        return item;
    }

    /// <summary>TASK-1013: <see cref="IAsyncConditionalUpdateStore{T}"/> over the compare-and-set above, with the
    /// condition compiled: this store decides on the document it read, under optimistic concurrency.</summary>
    Task<T?> IAsyncConditionalUpdateStore<T>.UpdateIfAsync(Guid guid, Expression<Func<T, bool>> condition, Action<T> update, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(condition);
        return UpdateIfAsync(guid, condition.Compile(), update, ct);
    }

    /// <inheritdoc />
    protected override async Task DeleteCoreAsync(T data, CancellationToken ct = default)
    {
        if (_documentStore == null || data == null || data.Guid == null || data.Guid == Guid.Empty)
        {
            return;
        }

        if (Session != null)
        {
            Session.Delete(IdOf(data.Guid.Value));
            return;
        }

        using var session = RavenIndexWait.Apply(_documentStore.OpenAsyncSession());
        session.Delete(IdOf(data.Guid.Value));
        await RavenIndexWait.SaveChangesAsync(session, IndexedCollection, ct).ConfigureAwait(false);
    }

    #endregion

    #region Query and Count Operations

    /// <inheritdoc />
    protected override async Task<long> CountCoreAsync(Expression<Func<T, bool>>? filter = null, CancellationToken ct = default)
    {
        filter = Expressions.RavenFilterRewriter.Rewrite(filter);   // TASK-221 — see above
        if (_documentStore == null)
        {
            return 0;
        }
        if (Expressions.RavenFilterRewriter.MatchesNothing(filter)) return 0;   // TASK-867

        if (Session != null)
        {
            if (filter != null)
            {
                return await RavenQueryRetry.RunAsync(() => Expressions.RavenFilterRewriter.Apply(Session.Query<T>(), filter).CountAsync(ct));
            }
            return await RavenQueryRetry.RunAsync(() => Session.Query<T>().CountAsync(ct));
        }

        using var session = RavenIndexWait.Apply(_documentStore.OpenAsyncSession());

        if (filter != null)
        {
            return await RavenQueryRetry.RunAsync(() => Expressions.RavenFilterRewriter.Apply(session.Query<T>(), filter).CountAsync(ct));
        }

        return await RavenQueryRetry.RunAsync(() => session.Query<T>().CountAsync(ct));
    }

    #endregion

    #region Utility Methods

    /// <inheritdoc />
    public override async Task<Guid> SaveAsync(T data, StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
    {
        // This overrides the PUBLIC wrapper, so it has to run the lazy-init + cancellation gate itself —
        // the same slip CR-H077 fixed for ReadAsync(Guid) in this class. Without it a Save as the first
        // operation on a store threw DatabaseDoesNotExistException instead of creating the database.
        // Found by TASK-241's upsert regression test; unrelated to the document id, and fixed here
        // because it is one line in a method that change already touches.
        await EnsureInitializedAsync(ct);
        if (_documentStore == null || data == null)
        {
            return Guid.Empty;
        }

        // TASK-719: the Guid first, as CreateAsync does, so the delegate sees the entity's identity; it ran on a Guid-less
        // entity (measured).
        data.EnsureGuid();
        data = StoreDelegates.Apply(storeDelegate, data);

        if (Session != null)
        {
            await Session.StoreAsync(data, IdOf(data.Guid!.Value), ct);
            return data.Guid.Value;
        }

        using var session = RavenIndexWait.Apply(_documentStore.OpenAsyncSession());
        await session.StoreAsync(data, IdOf(data.Guid.Value), ct);
        await RavenIndexWait.SaveChangesAsync(session, IndexedCollection, ct).ConfigureAwait(false);

        return data.Guid.Value;
    }

    #endregion

    #region Core CRUD Operations - Bulk

    /// <inheritdoc />
    protected override Task<IEnumerable<T>> ReadCoreAsync(
        Expression<Func<T, bool>>? filter = null,
        OrderBy<T>? orderBy = null,
        int? limit = null,
        int? offset = null,
        CancellationToken ct = default)
        => QueryAsync(filter, orderBy, limit, offset, waitForIndex: _readingWriteTargets.Value, ct);

    // TASK-1167: set while this caller reads a write's targets; per call flow (AsyncLocal), never shared between callers.
    private readonly AsyncLocal<bool> _readingWriteTargets = new();

    /// <summary>
    /// TASK-1167: a write's targets are read from an index that has caught up. RavenDB answers a query from an index that
    /// may lag the documents, and a write that missed a document changed nothing and reported success (CI lost 1 of 80
    /// increments twice and 20 of 80 once; reproduced with indexing paused). The query waits up to
    /// <see cref="RavenIndexWait.Timeout"/> for non-stale results, and a timeout throws before anything is written. Reads
    /// keep answering at once (TASK-828 put the cost of freshness on the write). The targets are read through
    /// <c>ReadCore</c>, so a subclass that overrides it is still the one read path; the flag below tells the query to wait.
    /// </summary>
    protected override async Task<IEnumerable<T>> ReadWriteTargetsAsync(Expression<Func<T, bool>>? filter, CancellationToken ct)
    {
        await EnsureInitializedAsync(ct).ConfigureAwait(false);
        _readingWriteTargets.Value = true;
        try
        {
            return (await ReadCoreAsync(filter, null, null, null, ct).ConfigureAwait(false)).ToList();
        }
        finally
        {
            _readingWriteTargets.Value = false;
        }
    }

    private async Task<IEnumerable<T>> QueryAsync(
        Expression<Func<T, bool>>? filter, OrderBy<T>? orderBy, int? limit, int? offset, bool waitForIndex, CancellationToken ct)
    {
        if (_documentStore == null)
        {
            return Enumerable.Empty<T>();
        }

        filter = Expressions.RavenFilterRewriter.Rewrite(filter);   // TASK-221 — see above
        if (Expressions.RavenFilterRewriter.MatchesNothing(filter)) return Enumerable.Empty<T>();   // TASK-867

        var session = Session ?? RavenIndexWait.Apply(_documentStore.OpenAsyncSession());
        try
        {
            IRavenQueryable<T> query = session.Query<T>();
            if (waitForIndex) query = query.Customize(x => x.WaitForNonStaleResults(RavenIndexWait.Timeout));

            if (filter != null)
            {
                query = Expressions.RavenFilterRewriter.Apply(query, filter);
            }

            if (orderBy?.Fields.Count > 0)
            {
                IQueryable<T> sorted = query;
                for (int i = 0; i < orderBy.Fields.Count; i++)
                {
                    var field = orderBy.Fields[i];
                    var param = Expression.Parameter(typeof(T), "x");
                    var property = Expression.Property(param, field.PropertyName);
                    // TASK-1150 (the user's decision): a read orders as C# does or refuses. RavenDB orders strings case-folded
                    // (measured: "a apple B Banana Zebra" where C#'s ordinal gives "B Banana Zebra a apple") and its query has no
                    // ordinal sort, so a string key is refused by name.
                    var keyType = Nullable.GetUnderlyingType(property.Type) ?? property.Type;
                    if (keyType == typeof(string) || keyType == typeof(char))
                        throw new NotSupportedException(
                            $"RavenDB cannot order '{field.PropertyName}' as C# does: it sorts strings case-insensitively, and a sorted read "
                            + "follows C#'s ordinal order (TASK-1150). Order by another property, or sort the rows in memory.");
                    var lambda = Expression.Lambda(property, param);

                    var methodName = i == 0
                        ? (field.Descending ? "OrderByDescending" : "OrderBy")
                        : (field.Descending ? "ThenByDescending" : "ThenBy");

                    var method = typeof(Queryable).GetMethods()
                        .First(m => m.Name == methodName && m.GetParameters().Length == 2)
                        .MakeGenericMethod(typeof(T), property.Type);

                    sorted = (IQueryable<T>)method.Invoke(null, new object[] { sorted, lambda })!;
                }
                query = (IRavenQueryable<T>)sorted;
            }

            if (offset.HasValue)
            {
                query = (IRavenQueryable<T>)query.Skip(offset.Value);
            }

            if (limit.HasValue)
            {
                query = (IRavenQueryable<T>)query.Take(limit.Value);
            }

            return await RavenQueryRetry.RunAsync(() => query.ToListAsync(ct));
        }
        finally
        {
            if (Session == null)
            {
                session.Dispose();
            }
        }
    }

    /// <inheritdoc />
    protected override async Task CreateCoreAsync(IEnumerable<T> data, StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
    {
        if (_documentStore == null || data == null)
        {
            return;
        }

        if (Session != null)
        {
            foreach (var itemSource in data)
            {
                var item = itemSource;
                if (item == null) continue;
                // TASK-556 (CR-L190 reversed): a caller-supplied Guid is kept, as on every other path.
                item.EnsureGuid();
                item = StoreDelegates.Apply(storeDelegate, item);
                if (await Session.Advanced.ExistsAsync(IdOf(item.Guid!.Value), ct)) throw DuplicateCreateRefusal(null);
                await Session.StoreAsync(item, IdOf(item.Guid.Value), ct);
            }
            return;
        }

        // TASK-567: sessions with an empty change vector, not BulkInsert, which overwrites an existing id.
        foreach (var chunk in data.Where(x => x != null).Chunk(CreateChunkSize))
        {
            ct.ThrowIfCancellationRequested();
            using var session = RavenIndexWait.Apply(_documentStore.OpenAsyncSession());
            foreach (var itemSource in chunk)
            {
                // TASK-556 (CR-L190 reversed): a caller-supplied Guid is kept, as on every other path.
                itemSource.EnsureGuid();
                var item = StoreDelegates.Apply(storeDelegate, itemSource);
                await session.StoreAsync(item, string.Empty, IdOf(item.Guid!.Value), ct);
            }
            try
            {
                await RavenIndexWait.SaveChangesAsync(session, IndexedCollection, ct).ConfigureAwait(false);
            }
            catch (Raven.Client.Exceptions.ConcurrencyException ex)
            {
                throw DuplicateCreateRefusal(ex);
            }
        }
    }

    /// <inheritdoc />
    protected override async Task UpdateCoreAsync(IEnumerable<T> data, StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
    {
        if (_documentStore == null || data == null)
        {
            return;
        }

        // TASK-555: an entity that is not stored is reported, not created — the stored ones are still written.
        var missing = new List<Guid>();
        var session = Session ?? RavenIndexWait.Apply(_documentStore.OpenAsyncSession());
        try
        {
            foreach (var itemSource in data)
            {
                var item = itemSource;
                if (item == null)
                {
                    continue;
                }
                if (item.Guid == null || item.Guid == Guid.Empty)
                {
                    missing.Add(Guid.Empty);
                    continue;
                }

                item = StoreDelegates.Apply(storeDelegate, item);

                var existing = await session.LoadAsync<T>(IdOf(item.Guid.Value), ct);
                if (existing == null)
                {
                    missing.Add(item.Guid.Value);
                    continue;
                }
                // TASK-702: onto the tracked document, which keeps the cluster guard index its load brought.
                RavenTrackedCopy.Into(item, existing);
            }

            if (Session == null)
            {
                await RavenIndexWait.SaveChangesAsync(session, IndexedCollection, ct).ConfigureAwait(false);
            }
        }
        finally
        {
            if (Session == null)
            {
                session.Dispose();
            }
        }
        EntityNotFoundException.ThrowIfAny(typeof(T), missing);
    }

    /// <inheritdoc />
    protected override async Task DeleteCoreAsync(IEnumerable<T> data, CancellationToken ct = default)
    {
        if (_documentStore == null || data == null)
        {
            return;
        }

        var session = Session ?? RavenIndexWait.Apply(_documentStore.OpenAsyncSession());
        try
        {
            foreach (var item in data)
            {
                if (item == null || item.Guid == null || item.Guid == Guid.Empty)
                {
                    continue;
                }

                session.Delete(IdOf(item.Guid.Value));
            }

            if (Session == null)
            {
                await RavenIndexWait.SaveChangesAsync(session, IndexedCollection, ct).ConfigureAwait(false);
            }
        }
        finally
        {
            if (Session == null)
            {
                session.Dispose();
            }
        }
    }

    #endregion

    #region Index Operations

    /// <summary>
    /// Creates an index on the RavenDB collection for this store.
    /// </summary>
    /// <param name="indexName">The name of the index.</param>
    /// <param name="indexDefinition">The index definition function.</param>
    /// <param name="ct">Cancellation token.</param>
    public async Task CreateIndexAsync(
        string indexName,
        System.Action<IndexDefinitionBuilder<T>> indexDefinition,
        CancellationToken ct = default)
    {
        if (_documentStore == null)
        {
            return;
        }

        var builder = new IndexDefinitionBuilder<T>();
        indexDefinition(builder);
        var indexDefinitionFinal = builder.ToIndexDefinition(conventions: _documentStore.Conventions);
        indexDefinitionFinal.Name = indexName;

        await _documentStore.Maintenance.ForDatabase(_documentStore.Database)
            .SendAsync(new PutIndexesOperation(indexDefinitionFinal), ct);
    }

    /// <summary>
    /// Drops a specific index by name.
    /// </summary>
    /// <param name="indexName">The name of the index to drop.</param>
    /// <param name="ct">Cancellation token.</param>
    public async Task DropIndexAsync(string indexName, CancellationToken ct = default)
    {
        if (_documentStore == null)
        {
            return;
        }

        await _documentStore.Maintenance.ForDatabase(_documentStore.Database)
            .SendAsync(new DeleteIndexOperation(indexName), ct);
    }

    #endregion

    // The collection this store writes, so a save waits only for the indexes over it (TASK-999).
    private string? IndexedCollection => _documentStore?.Conventions.GetCollectionName(typeof(T));

    #region Database Utilities

    /// <summary>
    /// Check if the database exists.
    /// </summary>
    public bool DatabaseExists()
    {
        var dbName = _documentStore?.Database;
        if (string.IsNullOrEmpty(dbName))
        {
            return true;
        }

        var databaseRecord = _documentStore!.Maintenance.Server.SendAsync(
            new GetDatabaseRecordOperation(dbName)
        ).GetAwaiter().GetResult();

        return databaseRecord != null;
    }

    /// <summary>
    /// Create the database if it doesn't exist, and wait until it answers.
    /// </summary>
    /// <remarks>TASK-996: safe when other clients create the same database at the same moment; see
    /// <see cref="RavenDatabaseBootstrap"/>.</remarks>
    public void EnsureDatabaseExists()
    {
        var dbName = _documentStore?.Database;
        if (string.IsNullOrEmpty(dbName)) return;
        RavenDatabaseBootstrap.EnsureReady(_documentStore!, dbName);
    }

    /// <summary>
    /// Checks if the RavenDB server is reachable.
    /// </summary>
    /// <returns>True if the server is reachable, false otherwise.</returns>
    public bool IsHealthy()
    {
        if (_documentStore == null)
        {
            return false;
        }

        try
        {
            using var session = RavenIndexWait.Apply(_documentStore.OpenSession());
            session.Query<T>().Take(0).ToList();
            return true;
        }
        catch
        {
            return false;
        }
    }

    #endregion

    #region Server-side PropertyUpdate (TASK-827)

    /// <inheritdoc />
    /// <remarks>
    /// TASK-827: when every assignment is one RavenDB's patch JavaScript computes exactly
    /// (<see cref="RavenPropertyUpdatePatch"/>) and no unit of work is active, each matching document is patched on the
    /// server, all in one <c>SaveChangesAsync</c>: one transaction, and an increment cannot lose a concurrent one.
    /// Otherwise (a decimal or floating-point value, a computed set, a session given to the store) the exact
    /// read-modify-save path.
    /// </remarks>
    public override async Task UpdateAsync(Expression<Func<T, bool>> filter, PropertyUpdate<T> updates, CancellationToken ct = default)
    {
        RequireFilter(filter, "update");
        RequireBoundedFilter(filter, "update");
        if (updates.Assignments.Count == 0) return;
        if (!await TryPatchAsync(() => ReadWriteTargetsAsync(filter, ct), updates, ct).ConfigureAwait(false))
            await base.UpdateAsync(filter, updates, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public override async Task UpdateAllAsync(PropertyUpdate<T> updates, CancellationToken ct = default)
    {
        if (updates.Assignments.Count == 0) return;
        if (!await TryPatchAsync(() => ReadWriteTargetsAsync(null, ct), updates, ct).ConfigureAwait(false))
            await base.UpdateAllAsync(updates, ct).ConfigureAwait(false);
    }

    private async Task<bool> TryPatchAsync(Func<Task<IEnumerable<T>>> matching, PropertyUpdate<T> updates, CancellationToken ct)
    {
        if (Session != null) return false;
        var patch = RavenPropertyUpdatePatch.TryBuild(updates);
        if (patch == null) return false;

        var ids = (await matching().ConfigureAwait(false)).Where(x => x?.Guid != null).Select(x => IdOf(x.Guid!.Value)).ToList();
        if (ids.Count == 0) return true;
        using var session = RavenIndexWait.Apply(_documentStore!.OpenAsyncSession());
        foreach (var id in ids)
            session.Advanced.Defer(new Raven.Client.Documents.Commands.Batches.PatchCommandData(id, null, patch, null));
        try
        {
            await RavenIndexWait.SaveChangesAsync(session, IndexedCollection, ct).ConfigureAwait(false);
        }
        catch (Exception e) when (e.Message.Contains(RavenPropertyUpdatePatch.OverflowMarker))
        {
            throw new OverflowException($"An increment on {typeof(T).Name} overflowed its type (or 2^53 for a long); nothing was written.", e);
        }
        return true;
    }

    #endregion

    #region Aggregation

    /// <summary>
    /// Executes an aggregation query: the filtered documents are read in one query and aggregated client-side by
    /// <see cref="AggregateHelper.LinqAggregateAsync{T}"/>, for every GROUP BY shape.
    /// </summary>
    public async Task<IReadOnlyList<AggregateResult>> AggregateAsync(
        AggregateQuery<T> query,
        CancellationToken ct = default)
    {
        await EnsureInitializedAsync(ct).ConfigureAwait(false);   // TASK-886 — see RavenDBStore.Aggregate
        if (_documentStore == null) return Array.Empty<AggregateResult>();

        // TASK-868: the stores' translator pre-pass — see RavenDBStore.Aggregate.
        var filter = Expressions.RavenFilterRewriter.Rewrite(query.Filter);
        if (Expressions.RavenFilterRewriter.MatchesNothing(filter)) return await AggregateHelper.LinqAggregateAsync(Array.Empty<T>(), query, ct);

        var session = Session ?? RavenIndexWait.Apply(_documentStore.OpenAsyncSession());
        try
        {
            // TASK-877: every GROUP BY shape aggregates client-side — see RavenDBStore.Aggregate.
            IQueryable<T> q = filter != null ? Expressions.RavenFilterRewriter.Apply(session.Query<T>(), filter) : session.Query<T>();

            var data = await RavenQueryRetry.RunAsync(() => q.ToListAsync(ct));
            return await AggregateHelper.LinqAggregateAsync(data, query, ct);
        }
        finally
        {
            if (Session == null)
                session.Dispose();
        }
    }

    #endregion

    /// <summary>
    /// Disposes the underlying document store only when this store owns it (created from a connection
    /// string or Settings.CreateDocumentStore). An externally-supplied store is left untouched.
    /// </summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_ownsStore)
        {
            _documentStore?.Dispose();
        }
        GC.SuppressFinalize(this);
    }
}
