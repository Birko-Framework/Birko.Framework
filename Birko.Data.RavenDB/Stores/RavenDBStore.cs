using Birko.Data.Models;
using Birko.Data.Stores;
using ISettings = Birko.Configuration.ISettings;
using Raven.Client.Documents;
using Raven.Client.Documents.Conventions;
using Raven.Client.Documents.Linq;
using Raven.Client.Documents.Operations.Indexes;
using Raven.Client.ServerWide;
using Raven.Client.ServerWide.Operations;
using System;
using Birko.Data.Exceptions;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;

namespace Birko.Data.RavenDB.Stores;

/// <summary>
/// RavenDB implementation of IBulkStore for document-based storage with bulk operations.
/// </summary>
public class RavenDBStore<T>
    : AbstractBulkStore<T>
    , ISettingsStore<Settings>, ISettingsStore<Birko.Configuration.ISettings>
    , ITransactionalStore<T, Raven.Client.Documents.Session.IDocumentSession>
    , IAggregatableStore<T>
    , IRealtimeReadStore<T>
    , IRavenConnectedStore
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
    public Raven.Client.Documents.Session.IDocumentSession? TransactionContext { get; private set; }

    /// <summary>
    /// TASK-700: the session this store's operations run in: its own <see cref="TransactionContext"/>, else the session
    /// its flow publishes for this database (<see cref="Data.Stores.AmbientSession{TSession}"/>), which a
    /// <c>RavenDbUnitOfWork</c> or a localized write boundary publishes. Null outside any: each operation then opens and
    /// saves a session of its own.
    /// </summary>
    private Raven.Client.Documents.Session.IDocumentSession? Session
        => TransactionContext ?? Data.Stores.AmbientSession<Raven.Client.Documents.Session.IDocumentSession>.Find(AmbientKey);

    /// <inheritdoc />
    public string? AmbientKey => RavenAmbientKey.Of(_documentStore);

    /// <inheritdoc />
    object? IRavenConnectedStore.GivenSession => TransactionContext;

    /// <inheritdoc />
    public void SetTransactionContext(Raven.Client.Documents.Session.IDocumentSession? context)
    {
        TransactionContext = context;
    }

    /// <summary>
    /// Initializes a new instance of the RavenDBStore class.
    /// </summary>
    public RavenDBStore()
    {
    }

    /// <summary>
    /// Initializes a new instance with a connection string.
    /// </summary>
    /// <param name="connectionString">The RavenDB server URL.</param>
    /// <param name="databaseName">The database name.</param>
    public RavenDBStore(string connectionString, string? databaseName = null)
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
    public RavenDBStore(IDocumentStore documentStore)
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
    protected override void InitCore()
    {
        // TASK-812: every public operation passes through Init first, so a store that was never configured refuses here (reads too: an empty answer from a store that cannot look is a false one), as the SQL stores do (TASK-170).
        if (_documentStore == null)
            throw new InvalidOperationException(
                $"{GetType().Name} has no RavenDB document store: call SetSettings with the store's settings first.");
        EnsureDatabaseExists();
    }

    /// <inheritdoc />
    protected override void DestroyCore()
    {
        var dbName = _documentStore?.Database;
        if (!string.IsNullOrEmpty(dbName))
        {
            _documentStore!.Maintenance.Server.SendAsync(
                new DeleteDatabasesOperation(dbName, hardDelete: true)
            ).GetAwaiter().GetResult();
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
    protected override Guid CreateCore(T data, StoreDataDelegate<T>? storeDelegate = null)
    {
        if (_documentStore == null || data == null) return Guid.Empty;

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
            if (Session.Advanced.Exists(IdOf(data.Guid.Value))) throw DuplicateCreateRefusal(null);
            Session.Store(data, IdOf(data.Guid.Value));
            return data.Guid.Value;
        }

        using var session = RavenIndexWait.Apply(_documentStore.OpenSession());
        session.Store(data, string.Empty, IdOf(data.Guid.Value));
        try
        {
            RavenIndexWait.SaveChanges(session, IndexedCollection);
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

    /// <summary>
    /// Documents per session in a bulk create. RavenDB's <c>BulkInsert</c> overwrites an existing id and has no
    /// "must not exist" form, so bulk create stores through sessions instead, each chunk one all-or-nothing batch
    /// (TASK-567). Slower than BulkInsert for very large loads, which is the price of Create meaning "new".
    /// </summary>
    private const int CreateChunkSize = 512;

    /// <inheritdoc cref="AsyncRavenDBStore{T}.ReadRealtimeAsync"/>
    public T? ReadRealtime(Guid guid) => Read(guid);

    /// <inheritdoc />
    public override T? Read(Guid guid)
    {
        // Run the lazy-init gate the base public wrappers provide before the load-by-id fast path,
        // so a Read as the first operation still creates the database (CR-H077).
        EnsureInitialized();
        if (_documentStore == null || guid == Guid.Empty) return null;

        if (Session != null)
        {
            return Session.Load<T>(IdOf(guid));
        }

        using var session = RavenIndexWait.Apply(_documentStore.OpenSession());
        return session.Load<T>(IdOf(guid));
    }

    /// <inheritdoc />
    public override IEnumerable<T> Read()
    {
        EnsureInitialized();
        if (_documentStore == null) return Enumerable.Empty<T>();

        if (Session != null)
        {
            return Session.Query<T>().ToList();
        }

        using var session = RavenIndexWait.Apply(_documentStore.OpenSession());
        return session.Query<T>().ToList();
    }

    /// <inheritdoc />
    protected override T? ReadCore(Expression<Func<T, bool>>? filter = null)
    {
        // TASK-221: RavenDB's LINQ provider translates NO collection Contains, in any spelling —
        // only its own .In(). Rewrite the portable form where the caller's expression arrives, so a
        // filter that works on every other backend works here too. Only
        // constCollection.Contains(x.Member) is rewritten; x.CollectionMember.Contains(const) is the
        // opposite direction, already translates, and is left alone.
        filter = Expressions.RavenFilterRewriter.Rewrite(filter);
        if (_documentStore == null) return null;
        if (Expressions.RavenFilterRewriter.MatchesNothing(filter)) return null;   // TASK-867

        if (Session != null)
        {
            if (filter != null)
            {
                return RavenQueryRetry.Run(() => Expressions.RavenFilterRewriter.Apply(Session.Query<T>(), filter).FirstOrDefault());
            }
            return RavenQueryRetry.Run(() => Session.Query<T>().FirstOrDefault());
        }

        using var session = RavenIndexWait.Apply(_documentStore.OpenSession());

        if (filter != null)
        {
            return RavenQueryRetry.Run(() => Expressions.RavenFilterRewriter.Apply(session.Query<T>(), filter).FirstOrDefault());
        }

        return RavenQueryRetry.Run(() => session.Query<T>().FirstOrDefault());
    }

    /// <inheritdoc />
    protected override void UpdateCore(T data, StoreDataDelegate<T>? storeDelegate = null)
    {
        if (_documentStore == null || data == null) return;
        // SH-M306 (TASK-555): Update stored the document whether or not it existed — an update of a missing entity
        // silently CREATED it. The load this method always did is the existence check; a miss now throws.
        if (data.Guid == null || data.Guid == Guid.Empty)
        {
            throw new EntityNotFoundException(typeof(T), data.Guid);
        }

        data = StoreDelegates.Apply(storeDelegate, data);

        if (Session != null)
        {
            var existing = Session.Load<T>(IdOf(data.Guid.Value))
                ?? throw new EntityNotFoundException(typeof(T), data.Guid);
            // TASK-702: onto the tracked document, which keeps the cluster guard index its load brought.
            RavenTrackedCopy.Into(data, existing);
            return;
        }

        using var session = RavenIndexWait.Apply(_documentStore.OpenSession());
        var existingItem = session.Load<T>(IdOf(data.Guid.Value))
            ?? throw new EntityNotFoundException(typeof(T), data.Guid);
        // TASK-702: onto the tracked document, which keeps the cluster guard index its load brought.
        RavenTrackedCopy.Into(data, existingItem);
        RavenIndexWait.SaveChanges(session, IndexedCollection);
    }

    /// <inheritdoc />
    protected override void DeleteCore(T data)
    {
        if (_documentStore == null || data == null || data.Guid == null || data.Guid == Guid.Empty) return;

        if (Session != null)
        {
            Session.Delete(IdOf(data.Guid.Value));
            return;
        }

        using var session = RavenIndexWait.Apply(_documentStore.OpenSession());
        session.Delete(IdOf(data.Guid.Value));
        RavenIndexWait.SaveChanges(session, IndexedCollection);
    }

    #endregion

    #region Query and Count Operations

    /// <inheritdoc />
    protected override long CountCore(Expression<Func<T, bool>>? filter = null)
    {
        filter = Expressions.RavenFilterRewriter.Rewrite(filter);   // TASK-221 — see above
        if (_documentStore == null) return 0;
        if (Expressions.RavenFilterRewriter.MatchesNothing(filter)) return 0;   // TASK-867

        if (Session != null)
        {
            if (filter != null)
            {
                return RavenQueryRetry.Run(() => Expressions.RavenFilterRewriter.Apply(Session.Query<T>(), filter).Count());
            }
            return RavenQueryRetry.Run(() => Session.Query<T>().Count());
        }

        using var session = RavenIndexWait.Apply(_documentStore.OpenSession());

        if (filter != null)
        {
            return RavenQueryRetry.Run(() => Expressions.RavenFilterRewriter.Apply(session.Query<T>(), filter).Count());
        }

        return RavenQueryRetry.Run(() => session.Query<T>().Count());
    }

    #endregion

    #region Core CRUD Operations - Bulk

    /// <inheritdoc />
    protected override IEnumerable<T> ReadCore(Expression<Func<T, bool>>? filter = null, OrderBy<T>? orderBy = null, int? limit = null, int? offset = null)
        => Query(filter, orderBy, limit, offset, waitForIndex: _readingWriteTargets.Value);

    // TASK-1167: set while this caller reads a write's targets; per call flow (AsyncLocal), never shared between callers.
    private readonly System.Threading.AsyncLocal<bool> _readingWriteTargets = new();

    /// <summary>
    /// TASK-1167: a write's targets are read from an index that has caught up. RavenDB answers a query from an index that
    /// may lag the documents, and a write that missed a document changed nothing and reported success (CI lost 1 of 80
    /// increments twice and 20 of 80 once; reproduced with indexing paused). The query waits up to
    /// <see cref="RavenIndexWait.Timeout"/> for non-stale results, and a timeout throws before anything is written. Reads
    /// keep answering at once (TASK-828 put the cost of freshness on the write). The targets are read through
    /// <c>ReadCore</c>, so a subclass that overrides it is still the one read path; the flag below tells the query to wait.
    /// </summary>
    protected override IEnumerable<T> ReadWriteTargets(Expression<Func<T, bool>>? filter)
    {
        EnsureInitialized();
        _readingWriteTargets.Value = true;
        try
        {
            return ReadCore(filter, null, null, null).ToList();
        }
        finally
        {
            _readingWriteTargets.Value = false;
        }
    }

    private IEnumerable<T> Query(Expression<Func<T, bool>>? filter, OrderBy<T>? orderBy, int? limit, int? offset, bool waitForIndex)
    {
        filter = Expressions.RavenFilterRewriter.Rewrite(filter);   // TASK-221 — see above
        if (_documentStore == null) return Enumerable.Empty<T>();
        if (Expressions.RavenFilterRewriter.MatchesNothing(filter)) return Enumerable.Empty<T>();   // TASK-867

        var session = Session ?? RavenIndexWait.Apply(_documentStore.OpenSession());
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

            return RavenQueryRetry.Run(() => query.ToList());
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
    protected override void CreateCore(IEnumerable<T> data, StoreDataDelegate<T>? storeDelegate = null)
    {
        if (_documentStore == null || data == null) return;

        if (Session != null)
        {
            foreach (var itemSource in data)
            {
                var item = itemSource;
                if (item == null) continue;
                // TASK-556 (CR-L190 reversed): a caller-supplied Guid is kept, as on every other path.
                item.EnsureGuid();
                item = StoreDelegates.Apply(storeDelegate, item);
                if (Session.Advanced.Exists(IdOf(item.Guid!.Value))) throw DuplicateCreateRefusal(null);
                Session.Store(item, IdOf(item.Guid.Value));
            }
            return;
        }

        foreach (var chunk in data.Where(x => x != null).Chunk(CreateChunkSize))
        {
            using var session = RavenIndexWait.Apply(_documentStore.OpenSession());
            foreach (var itemSource in chunk)
            {
                // TASK-556 (CR-L190 reversed): a caller-supplied Guid is kept, as on every other path.
                itemSource.EnsureGuid();
                var item = StoreDelegates.Apply(storeDelegate, itemSource);
                session.Store(item, string.Empty, IdOf(item.Guid!.Value));
            }
            try
            {
                RavenIndexWait.SaveChanges(session, IndexedCollection);
            }
            catch (Raven.Client.Exceptions.ConcurrencyException ex)
            {
                throw DuplicateCreateRefusal(ex);
            }
        }
    }

    /// <inheritdoc />
    protected override void UpdateCore(IEnumerable<T> data, StoreDataDelegate<T>? storeDelegate = null)
    {
        if (_documentStore == null || data == null) return;

        // TASK-555: an entity that is not stored is reported, not created — the stored ones are still written.
        var missing = new List<Guid>();
        var session = Session ?? RavenIndexWait.Apply(_documentStore.OpenSession());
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

                var existing = session.Load<T>(IdOf(item.Guid.Value));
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
                RavenIndexWait.SaveChanges(session, IndexedCollection);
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
    protected override void DeleteCore(IEnumerable<T> data)
    {
        if (_documentStore == null || data == null) return;

        var session = Session ?? RavenIndexWait.Apply(_documentStore.OpenSession());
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
                RavenIndexWait.SaveChanges(session, IndexedCollection);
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

    #endregion

    #region Server-side PropertyUpdate (TASK-827)

    /// <inheritdoc />
    /// <remarks>
    /// TASK-827: when every assignment is one RavenDB's patch JavaScript computes exactly
    /// (<see cref="RavenPropertyUpdatePatch"/>) and no unit of work is active, each matching document is patched on the
    /// server, all in one <c>SaveChanges</c>: one transaction, and an increment cannot lose a concurrent one. Otherwise
    /// (a decimal or floating-point value, a computed set, a session given to the store) the exact read-modify-save path.
    /// </remarks>
    public override void Update(Expression<Func<T, bool>> filter, PropertyUpdate<T> updates)
    {
        RequireFilter(filter, "update");
        RequireBoundedFilter(filter, "update");
        if (updates.Assignments.Count == 0) return;
        if (!TryPatch(() => ReadWriteTargets(filter), updates)) base.Update(filter, updates);
    }

    /// <inheritdoc />
    public override void UpdateAll(PropertyUpdate<T> updates)
    {
        if (updates.Assignments.Count == 0) return;
        if (!TryPatch(() => ReadWriteTargets(null), updates)) base.UpdateAll(updates);
    }

    private bool TryPatch(Func<IEnumerable<T>> matching, PropertyUpdate<T> updates)
    {
        if (Session != null) return false;
        var patch = RavenPropertyUpdatePatch.TryBuild(updates);
        if (patch == null) return false;

        var ids = matching().Where(x => x?.Guid != null).Select(x => IdOf(x.Guid!.Value)).ToList();
        if (ids.Count == 0) return true;
        using var session = RavenIndexWait.Apply(_documentStore!.OpenSession());
        foreach (var id in ids)
            session.Advanced.Defer(new Raven.Client.Documents.Commands.Batches.PatchCommandData(id, null, patch, null));
        try
        {
            RavenIndexWait.SaveChanges(session, IndexedCollection);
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
    /// Executes a synchronous aggregation query: the filtered documents are read in one query and aggregated
    /// client-side by <see cref="AggregateHelper.LinqAggregate{T}"/>, for every GROUP BY shape.
    /// </summary>
    public IReadOnlyList<AggregateResult> Aggregate(AggregateQuery<T> query)
    {
        // TASK-886: the store initialises first, as every read does; on a fresh store the aggregate threw
        // DatabaseDoesNotExistException where it answers the empty answer (one row for an ungrouped query).
        EnsureInitialized();
        if (_documentStore == null) return Array.Empty<AggregateResult>();

        // TASK-868: the stores' translator pre-pass, as every read takes it. Measured live before: a lifted ordering against
        // null missed rows under a NOT on the LINQ fallback (its in-memory re-check can only narrow), and `ids.Contains(x.Code)`
        // and `x => true` threw "Could not understand expression". A filter that folds to `false` aggregates no rows, without
        // a query: RavenDB refuses a constant predicate.
        var filter = Expressions.RavenFilterRewriter.Rewrite(query.Filter);
        if (Expressions.RavenFilterRewriter.MatchesNothing(filter)) return AggregateHelper.LinqAggregate(Array.Empty<T>(), query);

        var session = Session ?? RavenIndexWait.Apply(_documentStore.OpenSession());
        try
        {
            // TASK-877: one GROUP BY field used to send a facet query against the collection, and RavenDB refuses every
            // such query ("Facet query must be executed against static index", measured live for every filter). By the
            // user's decision it takes this LINQ path, as several GROUP BY fields already did. The whole matching set is
            // loaded (no paging, no streaming) and aggregated in memory.
            IQueryable<T> q = filter != null ? Expressions.RavenFilterRewriter.Apply(session.Query<T>(), filter) : session.Query<T>();

            var data = RavenQueryRetry.Run(() => q.ToList());
            return AggregateHelper.LinqAggregate(data, query);
        }
        finally
        {
            if (Session == null)
                session.Dispose();
        }
    }

    #endregion

    #region Health

    /// <summary>
    /// Checks if the RavenDB server is reachable by issuing a real (empty) query, mirroring the async
    /// store's IsHealthy. This is a genuine connectivity probe — unlike DatabaseExists(), which returns
    /// true for an empty database name without touching the server.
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
