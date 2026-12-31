using Birko.Data.Filters;
using Birko.Data.MongoDB.Aggregation;
using Birko.Data.MongoDB.ChangeStreams;
using Birko.Data.Stores;
using MongoDB.Bson;
using MongoDB.Driver;
using System;
using Birko.Data.Exceptions;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace Birko.Data.MongoDB.Stores
{
    /// <summary>
    /// Async MongoDB data store for CRUD and bulk operations.
    /// </summary>
    /// <typeparam name="T">The type of entity, must inherit from <see cref="Models.AbstractModel"/>.</typeparam>
    public class AsyncMongoDBStore<T>
        : Data.Stores.AbstractAsyncBulkStore<T>
        , Data.Stores.ISettingsStore<Settings>, Data.Stores.ISettingsStore<Birko.Configuration.ISettings>
        , Data.Stores.IAsyncTransactionalStore<T, IClientSessionHandle>
        , Data.Stores.IAsyncAggregatableStore<T>
        , IMongoConnectedStore
        , Data.Stores.IAsyncConditionalUpdateStore<T>
        where T : Data.Models.AbstractModel
    {
        /// <summary>
        /// Gets the MongoDB client.
        /// </summary>
        public MongoDB.MongoDBClient? Client { get; private set; }

        /// <inheritdoc />
        public IClientSessionHandle? TransactionContext { get; private set; }

        /// <summary>
        /// TASK-700: the session this store's operations run in: its own <see cref="TransactionContext"/>, else the session
        /// its flow publishes for this database (<see cref="Data.Stores.AmbientSession{TSession}"/>), which a
        /// <c>MongoDbUnitOfWork</c> or a localized write boundary publishes. Null outside any.
        /// </summary>
        private IClientSessionHandle? Session
            => TransactionContext ?? Data.Stores.AmbientSession<IClientSessionHandle>.Find(AmbientKey);

        /// <summary>The key a session for this store's database is published under: its client settings' id.</summary>
        public string? AmbientKey => Client?.Settings.GetId();

        /// <inheritdoc />
        public void SetTransactionContext(IClientSessionHandle? context)
        {
            TransactionContext = context;
        }

        /// <summary>
        /// Gets the collection for this store.
        /// </summary>
        protected IMongoCollection<T>? Collection
        {
            get
            {
                if (Client != null)
                {
                    return Client.GetCollection<T>();
                }
                return null;
            }
        }

        /// <summary>
        /// Initializes a new instance of the AsyncMongoDBStore class.
        /// </summary>
        public AsyncMongoDBStore()
        {
        }

        /// <summary>
        /// Sets the connection settings.
        /// </summary>
        /// <param name="settings">The MongoDB settings to use.</param>
        public virtual void SetSettings(MongoDB.Stores.Settings settings)
        {
            if (settings != null)
            {
                Client = new MongoDB.MongoDBClient(settings);
            }
        }

        /// <summary>
        /// Sets the connection settings via the ISettings interface.
        /// </summary>
        /// <param name="settings">The settings to use.</param>
        public virtual void SetSettings(Birko.Configuration.ISettings settings)
        {
            if (settings is MongoDB.Stores.Settings mongoSettings)
            {
                SetSettings(mongoSettings);
            }
        }

        // CR-M118: no public ReadAsync(Guid) override. It bypassed EnsureInitializedAsync (which also
        // observes the CancellationToken) and was redundant — the base ReadAsync(Guid) routes through
        // ReadAsync(filter) → ReadCoreAsync with correct init/cancellation behavior.

        /// <inheritdoc />

        /// <summary>
        /// Starts a find that participates in <see cref="TransactionContext"/> when one is set.
        /// </summary>
        /// <remarks>
        /// TASK-240. Every read used to go straight to <c>Collection.Find(...)</c> with no session, so
        /// inside a transaction a caller could not see its own uncommitted writes — read-then-write logic
        /// got the pre-transaction snapshot. That is a wrong answer rather than a missing feature, and it
        /// was invisible because the write paths did pass the session, so the store looked transactional.
        /// </remarks>
        /// <remarks>
        /// Takes the collection rather than reading the nullable <c>Collection</c> property, so the
        /// invariant every caller already keeps - each guards <c>Collection == null</c> first - is
        /// checked by the compiler instead of asserted with <c>!</c> or a comment. <c>Find</c> is an
        /// extension method, so a null receiver here would NOT have warned; only the instance-method
        /// <c>CountDocumentsAsync</c> below did, which is why one of two identical hazards was visible.
        /// </remarks>
        private IFindFluent<T, T> FindIn(IMongoCollection<T> collection, FilterDefinition<T> filter)
            => Session != null
                ? collection.Find(Session, filter, MongoCollation.Find)
                : collection.Find(filter, MongoCollation.Find);

        /// <summary>
        /// Counts within <see cref="TransactionContext"/> when one is set. See <see cref="FindIn"/>.
        /// </summary>
        private Task<long> CountIn(IMongoCollection<T> collection, FilterDefinition<T> filter, CancellationToken ct)
            => Session != null
                ? collection.CountDocumentsAsync(Session, filter, MongoCollation.Count, ct)
                : collection.CountDocumentsAsync(filter, MongoCollation.Count, ct);

        protected override async Task<T?> ReadCoreAsync(Expression<Func<T, bool>>? filter = null, CancellationToken ct = default)
        {
            // TASK-218: on .NET 9+ an array's `set.Contains(x.Col)` binds to
            // MemoryExtensions.Contains, which the driver's LINQ translator does not know —
            // NotSupportedException("Specified method is not supported"), naming no method. Rewrite it
            // to Enumerable.Contains here, where the caller's expression arrives, so every driver
            // hand-off below sees one shape. Measured: only MongoDB needs this; SQL and
            // ElasticSearch evaluate the operand themselves and were already correct.
            filter = Data.Expressions.SpanContains.Rewrite(filter);
            filter = MongoStringComparison.Checked(Data.Expressions.NullOrderingFold.Rewrite(filter));   // TASK-867: `$gte: null` matches the null rows
            if (Collection == null)
            {
                return null;
            }

            if (filter == null)
            {
                return await FindIn(Collection, FilterDefinition<T>.Empty).FirstOrDefaultAsync(ct);
            }

            return await FindIn(Collection, filter).FirstOrDefaultAsync(ct);
        }

        /// <summary>
        /// Reads all entities from MongoDB.
        /// </summary>
        public async Task<IEnumerable<T>> ReadAllAsync(CancellationToken ct = default)
        {
            await EnsureInitializedAsync(ct);   // TASK-812: the gate, which refuses an unconfigured store
            if (Collection == null)
            {
                return await Task.FromResult(Enumerable.Empty<T>());
            }

            return await FindIn(Collection, Builders<T>.Filter.Empty).ToListAsync(ct);
        }

        /// <inheritdoc />
        protected override async Task<long> CountCoreAsync(Expression<Func<T, bool>>? filter = null, CancellationToken ct = default)
        {
            filter = Data.Expressions.SpanContains.Rewrite(filter);   // TASK-218 — see above
            filter = MongoStringComparison.Checked(Data.Expressions.NullOrderingFold.Rewrite(filter));   // TASK-867: `$gte: null` matches the null rows
            if (Collection == null)
            {
                return 0;
            }

            if (filter == null)
            {
                return await CountIn(Collection, FilterDefinition<T>.Empty, ct);
            }

            return await CountIn(Collection, filter, ct);
        }

        /// <inheritdoc />

        /// <summary>
        /// TASK-625: a write refused for a duplicate key, single (<c>MongoWriteException</c>) or bulk
        /// (<c>MongoBulkWriteException</c>), anywhere in the exception chain. Note: <c>InsertMany</c> is ordered, so the
        /// documents before the duplicate are already stored when it throws.
        /// </summary>
        protected override bool IsDuplicateKeyException(Exception ex)
        {
            for (var e = ex; e != null; e = e.InnerException)
            {
                if (e is MongoWriteException w && w.WriteError?.Category == ServerErrorCategory.DuplicateKey) return true;
                if (e is MongoBulkWriteException bw && bw.WriteErrors.Any(x => x.Category == ServerErrorCategory.DuplicateKey)) return true;
            }
            return false;
        }

        protected override async Task<Guid> CreateCoreAsync(T data, Data.Stores.StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
        {
            if (Collection == null || data == null)
            {
                return Guid.Empty;
            }

            data.EnsureGuid();
            data = StoreDelegates.Apply(storeDelegate, data);

            if (Session != null)
                await Collection.InsertOneAsync(Session, data, null, ct);
            else
                await Collection.InsertOneAsync(data, null, ct);

            return StoreDelegates.RequireIdentity(data); // TASK-456
        }

        /// <inheritdoc />
        protected override async Task UpdateCoreAsync(T data, Data.Stores.StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
        {
            if (Collection == null || data == null)
            {
                return;
            }
            if (data.Guid == null || data.Guid == Guid.Empty)
            {
                throw new EntityNotFoundException(typeof(T), data.Guid);
            }

            data = StoreDelegates.Apply(storeDelegate, data);

            if (!await ReplaceExistingAsync(data, ct))
            {
                throw new EntityNotFoundException(typeof(T), data.Guid);
            }
        }

        /// <summary>SH-M306 (TASK-555): a replace that matched no document means the entity is not stored. An
        /// unacknowledged write concern reports no count, so only an acknowledged zero is a miss.</summary>
        private async Task<bool> ReplaceExistingAsync(T item, CancellationToken ct)
        {
            var filter = new ModelByGuid<T>(item.Guid!.Value).Filter();
            var result = Session != null
                ? await Collection!.ReplaceOneAsync(Session, filter, item, new ReplaceOptions { IsUpsert = false, Collation = Collation.Simple }, ct)
                : await Collection!.ReplaceOneAsync(filter, item, new ReplaceOptions { IsUpsert = false, Collation = Collation.Simple }, ct);
            return !result.IsAcknowledged || result.MatchedCount > 0;
        }

        /// <summary>
        /// TASK-1013 — a compare-and-set on one document: reads it by id, and when <paramref name="condition"/> holds
        /// applies <paramref name="update"/> and replaces it with a filter on the id AND the condition. A single-document
        /// write is atomic in MongoDB, so the replace matches only while the stored document still satisfies the condition:
        /// of concurrent claims exactly one matches, and the entity is returned only when the replace matched one document.
        /// </summary>
        /// <remarks>
        /// Allowed inside a session (<see cref="SetTransactionContext"/> or an ambient unit of work): the replace runs in
        /// it and reports its match at once; a competing transaction that touched the document fails with a write
        /// conflict rather than winning too. The driver translates the condition; one it cannot translate is refused.
        /// An unacknowledged write concern reports no match count, so the claim cannot be decided and is refused.
        /// </remarks>
        /// <inheritdoc cref="Data.Stores.IAsyncConditionalUpdateStore{T}.UpdateIfAsync"/>
        public async Task<T?> UpdateIfAsync(Guid guid, Expression<Func<T, bool>> condition, Action<T> update, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(condition);
            ArgumentNullException.ThrowIfNull(update);
            await EnsureInitializedAsync(ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            if (Collection == null || guid == Guid.Empty) return null;

            // TASK-218 / TASK-867: the same rewrites every filter this store hands the driver gets.
            var rewritten = MongoStringComparison.Checked(Data.Expressions.NullOrderingFold.Rewrite(Data.Expressions.SpanContains.Rewrite(condition)))!;
            var filter = Data.Expressions.ExpressionParameterReplacer.AndAlso(new ModelByGuid<T>(guid).Filter(), rewritten);

            var item = await FindIn(Collection, new ModelByGuid<T>(guid).Filter()).FirstOrDefaultAsync(ct).ConfigureAwait(false);
            if (item == null || !condition.Compile()(item)) return null;
            update(item);
            if (item.Guid != guid)
                throw new InvalidOperationException($"UpdateIfAsync's update changed the id of {typeof(T).Name} {guid}; an update must not change it.");

            var result = Session != null
                ? await Collection.ReplaceOneAsync(Session, filter, item, new ReplaceOptions { IsUpsert = false, Collation = Collation.Simple }, ct).ConfigureAwait(false)
                : await Collection.ReplaceOneAsync(filter, item, new ReplaceOptions { IsUpsert = false, Collation = Collation.Simple }, ct).ConfigureAwait(false);
            if (!result.IsAcknowledged)
                throw new InvalidOperationException(
                    "UpdateIfAsync needs the replace's match count; an unacknowledged write concern does not report it.");
            return result.MatchedCount == 1 ? item : null;
        }

        /// <inheritdoc />
        protected override async Task DeleteCoreAsync(T data, CancellationToken ct = default)
        {
            if (Collection == null || data == null || data.Guid == null || data.Guid == Guid.Empty)
            {
                return;
            }

            var filter = new ModelByGuid<T>(data.Guid.Value).Filter();
            if (Session != null)
                await Collection.DeleteOneAsync(Session, filter, MongoCollation.Delete, ct);
            else
                await Collection.DeleteOneAsync(filter, MongoCollation.Delete, ct);
        }

        /// <inheritdoc />
        public override async Task<Guid> SaveAsync(T data, Data.Stores.StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
        {
            await EnsureInitializedAsync(ct);   // TASK-812: the gate first, so an unconfigured store refuses
            if (Collection == null || data == null)
            {
                return await Task.FromResult(Guid.Empty);
            }

            if (data.Guid == null || data.Guid == Guid.Empty)
            {
                await CreateAsync(data, storeDelegate, ct);
                return data.Guid ?? Guid.Empty;
            }
            else
            {
                // CR-M119: the native-upsert fast path must still honor the init/cancellation contract
                // (the create branch gets it via CreateAsync; this branch previously did not).
                await EnsureInitializedAsync(ct);
                // TASK-555: the delegate ran on the create branch but was skipped here — a Save that updated never
                // applied it. The native upsert already stores an unstored Guid (SH-M309 does not apply).
                data = StoreDelegates.Apply(storeDelegate, data);

                var filter = new ModelByGuid<T>(StoreDelegates.RequireIdentity(data)).Filter(); // TASK-456
                try
                {
                    if (Session != null)
                        await Collection.ReplaceOneAsync(Session, filter, data, new ReplaceOptions { IsUpsert = true, Collation = Collation.Simple }, ct);
                    else
                        await Collection.ReplaceOneAsync(filter, data, new ReplaceOptions { IsUpsert = true, Collation = Collation.Simple }, ct);
                }
                catch (Exception ex) when (ex is not StoreUniqueViolationException && IsDuplicateKeyException(ex))
                {
                    // TASK-719: the native upsert bypasses the create path that names a collision; the driver's
                    // MongoWriteException reached the caller (measured).
                    throw StoreException.UniqueViolation(typeof(T), ex);
                }
                return StoreDelegates.RequireIdentity(data); // TASK-456
            }
        }

        /// <inheritdoc />
        protected override async Task InitCoreAsync(CancellationToken ct = default)
        {
            // TASK-812: every public operation passes through Init first, so a store that was never configured refuses here (reads too: an empty answer from a store that cannot look is a false one), as the SQL stores do (TASK-170).
            if (Client == null)
                throw new InvalidOperationException(
                    $"{GetType().Name} has no MongoDB client: call SetSettings with the store's settings first.");
            // MongoDB is schema-less, so no initialization needed
            // Collections are created automatically on first write
            await Task.CompletedTask;
        }

        /// <inheritdoc />
        protected override async Task DestroyCoreAsync(CancellationToken ct = default)
        {
            if (Client != null)
            {
                var collectionName = Birko.Data.Models.StorageName.Of(typeof(T));   // TASK-1024: the name the store writes under
                await Task.Run(() => Client.DropCollection<T>(collectionName), ct);
            }
        }


        #region Bulk Operations (IAsyncBulkStore<T>)

        /// <inheritdoc />
        protected override async Task<IEnumerable<T>> ReadCoreAsync(
            Expression<Func<T, bool>>? filter = null,
            Data.Stores.OrderBy<T>? orderBy = null,
            int? limit = null,
            int? offset = null,
            CancellationToken ct = default)
        {
            if (Collection == null)
            {
                return await Task.FromResult(Enumerable.Empty<T>());
            }
            filter = Data.Expressions.SpanContains.Rewrite(filter);   // TASK-218 — see above
            filter = MongoStringComparison.Checked(Data.Expressions.NullOrderingFold.Rewrite(filter));   // TASK-867: `$gte: null` matches the null rows

            var query = FindIn(Collection, filter ?? FilterDefinition<T>.Empty);

            if (orderBy?.Fields.Count > 0)
            {
                var sortBuilder = Builders<T>.Sort;
                var sorts = orderBy.Fields.Select(f => f.Descending
                    ? sortBuilder.Descending(f.PropertyName)
                    : sortBuilder.Ascending(f.PropertyName));
                query = query.Sort(sortBuilder.Combine(sorts));
            }

            if (offset.HasValue)
            {
                query = query.Skip(offset.Value);
            }

            if (limit.HasValue)
            {
                query = query.Limit(limit.Value);
            }

            var cursor = await query.ToCursorAsync(ct);
            var results = new List<T>();
            while (await cursor.MoveNextAsync(ct))
            {
                results.AddRange(cursor.Current);
            }
            return results;
        }

        /// <inheritdoc />
        protected override async Task CreateCoreAsync(
            IEnumerable<T> data,
            Data.Stores.StoreDataDelegate<T>? storeDelegate = null,
            CancellationToken ct = default)
        {
            if (Collection == null || data == null)
            {
                return;
            }

            var itemsToCreate = data.Where(x => x != null).ToList();
            if (itemsToCreate.Count == 0)
            {
                return;
            }

            for (var itemIndex = 0; itemIndex < itemsToCreate.Count; itemIndex++)
            {
                var item = itemsToCreate[itemIndex];
                item.EnsureGuid();
                item = StoreDelegates.Apply(storeDelegate, item);
                itemsToCreate[itemIndex] = item; // the list is what gets persisted
            }

            if (Session != null)
                await Collection.InsertManyAsync(Session, itemsToCreate, null, ct);
            else
                await Collection.InsertManyAsync(itemsToCreate, null, ct);
        }

        /// <inheritdoc />
        protected override async Task UpdateCoreAsync(
            IEnumerable<T> data,
            Data.Stores.StoreDataDelegate<T>? storeDelegate = null,
            CancellationToken ct = default)
        {
            if (Collection == null || data == null)
            {
                return;
            }

            var itemsToUpdate = data.Where(x => x != null).ToList();
            if (itemsToUpdate.Count == 0)
            {
                return;
            }

            // TASK-555: an entity that is not stored is reported, not skipped — the stored ones are still written.
            var missing = new List<Guid>();
            for (var itemIndex = 0; itemIndex < itemsToUpdate.Count; itemIndex++)
            {
                var item = itemsToUpdate[itemIndex];
                if (item.Guid == null || item.Guid == Guid.Empty)
                {
                    missing.Add(Guid.Empty);
                    continue;
                }

                item = StoreDelegates.Apply(storeDelegate, item);
                itemsToUpdate[itemIndex] = item; // the list is what gets persisted

                if (!await ReplaceExistingAsync(item, ct))
                {
                    missing.Add(StoreDelegates.RequireIdentity(item)); // TASK-456
                }
            }
            EntityNotFoundException.ThrowIfAny(typeof(T), missing);
        }

        /// <inheritdoc />
        protected override async Task DeleteCoreAsync(IEnumerable<T> data, CancellationToken ct = default)
        {
            if (Collection == null || data == null)
            {
                return;
            }

            var guids = data
                .Where(x => x != null && x.Guid != null && x.Guid != Guid.Empty)
                .Select(x => x.Guid!.Value)
                .ToList();

            if (guids.Count == 0)
            {
                return;
            }

            var filter = new ModelsByGuid<T>(guids).Filter();
            if (Session != null)
                await Collection.DeleteManyAsync(Session, filter, MongoCollation.Delete, ct);
            else
                await Collection.DeleteManyAsync(filter, MongoCollation.Delete, ct);
        }

        /// <inheritdoc />
        public override async Task DeleteAsync(Expression<Func<T, bool>> filter, CancellationToken ct = default)
        {
            filter = Data.Expressions.SpanContains.Rewrite(filter)!;   // TASK-218 — see ReadCore
            // SH-M023 — see MongoDBStore.Delete; this override bypasses the base guard, so it repeats it.
            RequireFilter(filter, "delete");
            // TASK-212: the filter is present but may still cover everything. The driver renders
            // `!empty.Contains(x.F)` as `{ "F": { "$nin": [] } }` — a one-element document that
            // matches every document while looking like an ordinary predicate, so no guard on the
            // emitted query can see it. Checked here, on the expression, where the intent is plain.
            RequireBoundedFilter(filter, "delete");
            filter = MongoStringComparison.Checked(Data.Expressions.NullOrderingFold.Rewrite(filter))!;   // TASK-867, after the guard
            if (Collection == null) return;

            if (Session != null)
                await Collection.DeleteManyAsync(Session, filter, MongoCollation.Delete, ct);
            else
                await Collection.DeleteManyAsync(filter, MongoCollation.Delete, ct);
        }

        /// <inheritdoc />
        public override async Task UpdateAsync(Expression<Func<T, bool>> filter, Data.Stores.PropertyUpdate<T> updates, CancellationToken ct = default)
        {
            filter = Data.Expressions.SpanContains.Rewrite(filter)!;   // TASK-218 — see ReadCore
            // SH-M023 — see MongoDBStore.Delete.
            RequireFilter(filter, "update");
            // TASK-212: the filter is present but may still cover everything. The driver renders
            // `!empty.Contains(x.F)` as `{ "F": { "$nin": [] } }` — a one-element document that
            // matches every document while looking like an ordinary predicate, so no guard on the
            // emitted query can see it. Checked here, on the expression, where the intent is plain.
            RequireBoundedFilter(filter, "update");
            filter = MongoStringComparison.Checked(Data.Expressions.NullOrderingFold.Rewrite(filter))!;   // TASK-867, after the guard
            if (Collection == null || updates.Assignments.Count == 0) return;

            var combined = MongoPropertyUpdateTranslator.Build(updates);
            if (Session != null)
                await Collection.UpdateManyAsync(Session, filter, combined, MongoCollation.Update, ct);
            else
                await Collection.UpdateManyAsync(filter, combined, MongoCollation.Update, ct);
        }

        #endregion

        #region Change Streams

        /// <summary>
        /// Watches the collection for changes and yields change events as they arrive.
        /// Requires a MongoDB replica set or sharded cluster.
        /// </summary>
        /// <param name="options">Optional change stream configuration.</param>
        /// <param name="ct">Cancellation token to stop watching.</param>
        /// <returns>An async enumerable of change stream events.</returns>
        public async IAsyncEnumerable<ChangeStreamEvent<T>> WatchAsync(
            ChangeStreams.ChangeStreamOptions? options = null,
            [EnumeratorCancellation] CancellationToken ct = default)
        {
            if (Collection == null)
            {
                yield break;
            }

            var driverOptions = new global::MongoDB.Driver.ChangeStreamOptions();
            if (options != null)
            {
                driverOptions.FullDocument = options.FullDocument;

                if (options.BatchSize.HasValue)
                {
                    driverOptions.BatchSize = options.BatchSize.Value;
                }

                if (options.MaxAwaitTime.HasValue)
                {
                    driverOptions.MaxAwaitTime = options.MaxAwaitTime.Value;
                }

                if (options.ResumeAfter != null)
                {
                    driverOptions.ResumeAfter = options.ResumeAfter;
                }

                if (options.StartAfter != null)
                {
                    driverOptions.StartAfter = options.StartAfter;
                }
            }

            using var cursor = await Collection.WatchAsync(driverOptions, ct).ConfigureAwait(false);

            while (await cursor.MoveNextAsync(ct).ConfigureAwait(false))
            {
                foreach (var change in cursor.Current)
                {
                    yield return MapChangeStreamDocument(change);
                }
            }
        }

        private static ChangeStreamEvent<T> MapChangeStreamDocument(ChangeStreamDocument<T> change)
        {
            var evt = new ChangeStreamEvent<T>
            {
                FullDocument = change.FullDocument,
                ClusterTime = change.ClusterTime,
                ResumeToken = change.ResumeToken
            };

            evt.OperationType = change.OperationType switch
            {
                global::MongoDB.Driver.ChangeStreamOperationType.Insert => ChangeStreams.ChangeStreamOperationType.Insert,
                global::MongoDB.Driver.ChangeStreamOperationType.Update => ChangeStreams.ChangeStreamOperationType.Update,
                global::MongoDB.Driver.ChangeStreamOperationType.Replace => ChangeStreams.ChangeStreamOperationType.Replace,
                global::MongoDB.Driver.ChangeStreamOperationType.Delete => ChangeStreams.ChangeStreamOperationType.Delete,
                global::MongoDB.Driver.ChangeStreamOperationType.Invalidate => ChangeStreams.ChangeStreamOperationType.Invalidate,
                global::MongoDB.Driver.ChangeStreamOperationType.Drop => ChangeStreams.ChangeStreamOperationType.Drop,
                _ => ChangeStreams.ChangeStreamOperationType.Invalidate
            };

            evt.DocumentKey = ChangeStreams.ChangeStreamDocumentKeyResolver.Resolve(change.DocumentKey, change.FullDocument);

            return evt;
        }

        #endregion

        #region Aggregation

        /// <summary>
        /// Creates a new aggregation pipeline builder bound to this store's collection.
        /// </summary>
        /// <returns>A new <see cref="AggregationPipelineBuilder{T}"/> instance.</returns>
        public AggregationPipelineBuilder<T> Aggregate()
        {
            if (Collection == null)
            {
                throw new InvalidOperationException("Cannot create aggregation pipeline: store is not configured. Call SetSettings first.");
            }

            return new AggregationPipelineBuilder<T>(Collection);
        }

        #endregion

        #region Store-Level Aggregation

        /// <summary>
        /// Executes an aggregation query using MongoDB aggregation pipeline.
        /// Translates <see cref="AggregateQuery{T}"/> into $match + $group + $project stages.
        /// </summary>
        public async Task<IReadOnlyList<AggregateResult>> AggregateAsync(
            AggregateQuery<T> query,
            CancellationToken ct = default)
        {
            query.ThrowIfStringOrderNotOrdinal($"MongoDB aggregate of {typeof(T).Name}");   // TASK-907: before any data
            await EnsureInitializedAsync(ct);   // TASK-1003: the TASK-812 gate, as every read; this answered an empty list on an unconfigured store.

            // TASK-909: the simple collation, so a collection created with a default collation groups, matches and takes a
            // string $min / $max as the in-memory aggregation does (measured: it followed the collection's collation).
            var pipeline = Aggregate().WithCollation(Collation.Simple);

            // $match from filter
            if (query.Filter != null)
                pipeline.Match(query.Filter);

            var (groupDoc, projection) = StoreAggregationHelper.BuildGroupStage(query);
            pipeline.Group(groupDoc);
            pipeline.Project(projection);

            // Execute and map to AggregateResult
            var bsonResults = await pipeline.ToListAsync(ct);
            return StoreAggregationHelper.ReadResults(query, bsonResults);   // TASK-886
        }

        #endregion
    }
}
