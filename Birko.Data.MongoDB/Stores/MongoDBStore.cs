using Birko.Data.Filters;
using Birko.Data.MongoDB.Aggregation;
using Birko.Data.MongoDB.ChangeStreams;
using MongoDB.Bson;
using MongoDB.Driver;
using System;
using Birko.Data.Stores;
using Birko.Data.Exceptions;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;

namespace Birko.Data.MongoDB.Stores
{
    /// <summary>
    /// Synchronous MongoDB data store for CRUD and bulk operations.
    /// </summary>
    /// <typeparam name="T">The type of entity, must inherit from <see cref="Models.AbstractModel"/>.</typeparam>
    public class MongoDBStore<T>
        : Data.Stores.AbstractBulkStore<T>
        , Data.Stores.ISettingsStore<Settings>, Data.Stores.ISettingsStore<Birko.Configuration.ISettings>
        , Data.Stores.ITransactionalStore<T, IClientSessionHandle>
        , Data.Stores.IAggregatableStore<T>
        , IMongoConnectedStore
        where T : Models.MongoDBModel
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
        /// The settings for this store.
        /// </summary>
        protected MongoDB.Stores.Settings? _settings = null;

        /// <summary>
        /// Gets the collection for this store.
        /// </summary>
        protected IMongoCollection<T>? Collection
        {
            get
            {
                if (Client == null) return null;
                return Client.GetCollection<T>();
            }
        }

        /// <summary>
        /// Initializes a new instance of the MongoDBStore class.
        /// </summary>
        public MongoDBStore()
        {
        }

        /// <summary>
        /// Sets the connection settings.
        /// </summary>
        /// <param name="settings">The MongoDB settings to use.</param>
        public virtual void SetSettings(MongoDB.Stores.Settings settings)
        {
            _settings = settings;
            Client = new MongoDB.MongoDBClient(settings);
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

        /// <inheritdoc />
        protected override void InitCore()
        {
            // TASK-812: every public operation passes through Init first, so a store that was never configured refuses here (reads too: an empty answer from a store that cannot look is a false one), as the SQL stores do (TASK-170).
            if (Client == null)
                throw new InvalidOperationException(
                    $"{GetType().Name} has no MongoDB client: call SetSettings with the store's settings first.");
            // MongoDB is schema-less, so no initialization needed
            // Collections are created automatically on first write
        }

        /// <inheritdoc />
        protected override void DestroyCore()
        {
            if (Client == null) return;
            var collectionName = Birko.Data.Models.StorageName.Of(typeof(T));   // TASK-1024: the name the store writes under
            Client.DropCollection<T>(collectionName);
        }

        // CR-M117: no public Read(Guid) / Read() overrides. They bypassed the base wrappers'
        // EnsureInitialized gate (going straight to Collection.Find) and were redundant — the base
        // Read(Guid) routes through the single-result ReadCore(filter) and the parameterless Read()
        // through the bulk ReadCore below, both of which run lazy-init first.

        /// <inheritdoc />
        protected override T? ReadCore(Expression<Func<T, bool>>? filter = null)
        {
            // TASK-218: on .NET 9+ an array's `set.Contains(x.Col)` binds to
            // MemoryExtensions.Contains, which the driver's LINQ translator does not know —
            // NotSupportedException("Specified method is not supported"), naming no method. Rewrite it
            // to Enumerable.Contains here, where the caller's expression arrives, so every driver
            // hand-off below sees one shape. Measured: only MongoDB needs this; SQL and
            // ElasticSearch evaluate the operand themselves and were already correct.
            filter = Data.Expressions.SpanContains.Rewrite(filter);
            filter = MongoStringComparison.Checked(Data.Expressions.NullOrderingFold.Rewrite(filter));   // TASK-867: `$gte: null` matches the null rows
            if (Collection == null) return null;

            if (filter == null)
            {
                return Collection.Find(FilterDefinition<T>.Empty, MongoCollation.Find).FirstOrDefault();
            }

            return Collection.Find(filter, MongoCollation.Find).FirstOrDefault();
        }

        /// <inheritdoc />
        protected override long CountCore(Expression<Func<T, bool>>? filter = null)
        {
            filter = Data.Expressions.SpanContains.Rewrite(filter);   // TASK-218 — see above
            filter = MongoStringComparison.Checked(Data.Expressions.NullOrderingFold.Rewrite(filter));   // TASK-867: `$gte: null` matches the null rows
            if (Collection == null) return 0;

            if (filter == null)
            {
                return Collection.CountDocuments(FilterDefinition<T>.Empty, MongoCollation.Count);
            }

            return Collection.CountDocuments(filter, MongoCollation.Count);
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

        protected override Guid CreateCore(T data, Data.Stores.StoreDataDelegate<T>? storeDelegate = null)
        {
            if (Collection == null || data == null) return Guid.Empty;

            data.EnsureGuid();
            data = StoreDelegates.Apply(storeDelegate, data);

            if (Session != null)
                Collection.InsertOne(Session, data);
            else
                Collection.InsertOne(data);

            return StoreDelegates.RequireIdentity(data); // TASK-456
        }

        /// <inheritdoc />
        protected override void UpdateCore(T data, Data.Stores.StoreDataDelegate<T>? storeDelegate = null)
        {
            if (Collection == null || data == null) return;
            if (data.Guid == null || data.Guid == Guid.Empty)
            {
                throw new EntityNotFoundException(typeof(T), data.Guid);
            }

            data = StoreDelegates.Apply(storeDelegate, data);

            if (!ReplaceExisting(data))
            {
                throw new EntityNotFoundException(typeof(T), data.Guid);
            }
        }

        /// <summary>SH-M306 (TASK-555): a replace that matched no document means the entity is not stored. An
        /// unacknowledged write concern reports no count, so only an acknowledged zero is a miss.</summary>
        private bool ReplaceExisting(T item)
        {
            var filter = new ModelByGuid<T>(item.Guid!.Value).Filter();
            var result = Session != null
                ? Collection!.ReplaceOne(Session, filter, item, new ReplaceOptions { IsUpsert = false, Collation = Collation.Simple })
                : Collection!.ReplaceOne(filter, item, new ReplaceOptions { IsUpsert = false, Collation = Collation.Simple });
            return !result.IsAcknowledged || result.MatchedCount > 0;
        }

        /// <inheritdoc />
        protected override void DeleteCore(T data)
        {
            if (Collection == null || data == null || data.Guid == null || data.Guid == Guid.Empty) return;

            var filter = new ModelByGuid<T>(data.Guid.Value).Filter();
            if (Session != null)
                Collection.DeleteOne(Session, filter, MongoCollation.Delete);
            else
                Collection.DeleteOne(filter, MongoCollation.Delete);
        }

        #region Bulk Operations (IBulkStore<T>)

        /// <inheritdoc />
        protected override IEnumerable<T> ReadCore(Expression<Func<T, bool>>? filter = null, Data.Stores.OrderBy<T>? orderBy = null, int? limit = null, int? offset = null)
        {
            filter = Data.Expressions.SpanContains.Rewrite(filter);   // TASK-218 — see above
            filter = MongoStringComparison.Checked(Data.Expressions.NullOrderingFold.Rewrite(filter));   // TASK-867: `$gte: null` matches the null rows
            if (Collection == null) return Enumerable.Empty<T>();

            var query = Collection.Find(filter ?? FilterDefinition<T>.Empty, MongoCollation.Find);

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

            return query.ToList();
        }

        /// <inheritdoc />
        protected override void CreateCore(IEnumerable<T> data, Data.Stores.StoreDataDelegate<T>? storeDelegate = null)
        {
            if (Collection == null || data == null) return;

            var itemsToCreate = data.Where(x => x != null).ToList();
            if (itemsToCreate.Count == 0) return;

            for (var itemIndex = 0; itemIndex < itemsToCreate.Count; itemIndex++)
            {
                var item = itemsToCreate[itemIndex];
                item.EnsureGuid();
                item = StoreDelegates.Apply(storeDelegate, item);
                itemsToCreate[itemIndex] = item; // the list is what gets persisted
            }

            if (Session != null)
                Collection.InsertMany(Session, itemsToCreate);
            else
                Collection.InsertMany(itemsToCreate);
        }

        /// <inheritdoc />
        protected override void UpdateCore(IEnumerable<T> data, Data.Stores.StoreDataDelegate<T>? storeDelegate = null)
        {
            if (Collection == null || data == null) return;

            var itemsToUpdate = data.Where(x => x != null).ToList();
            if (itemsToUpdate.Count == 0) return;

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

                if (!ReplaceExisting(item))
                {
                    missing.Add(StoreDelegates.RequireIdentity(item)); // TASK-456
                }
            }
            EntityNotFoundException.ThrowIfAny(typeof(T), missing);
        }

        /// <inheritdoc />
        protected override void DeleteCore(IEnumerable<T> data)
        {
            if (Collection == null || data == null) return;

            var guids = data
                .Where(x => x != null && x.Guid != null && x.Guid != Guid.Empty)
                .Select(x => x.Guid!.Value)
                .ToList();

            if (guids.Count == 0) return;

            var filter = new ModelsByGuid<T>(guids).Filter();
            if (Session != null)
                Collection.DeleteMany(Session, filter, MongoCollation.Delete);
            else
                Collection.DeleteMany(filter, MongoCollation.Delete);
        }

        /// <inheritdoc />
        public override void Delete(Expression<Func<T, bool>> filter)
        {
            filter = Data.Expressions.SpanContains.Rewrite(filter)!;   // TASK-218 — see ReadCore
            // SH-M023: this override bypasses AbstractBulkStore's guard, so it repeats it. A null filter
            // reaches the driver as an empty predicate — DeleteMany over the whole collection.
            RequireFilter(filter, "delete");
            // TASK-212: the filter is present but may still cover everything. The driver renders
            // `!empty.Contains(x.F)` as `{ "F": { "$nin": [] } }` — a one-element document that
            // matches every document while looking like an ordinary predicate, so no guard on the
            // emitted query can see it. Checked here, on the expression, where the intent is plain.
            RequireBoundedFilter(filter, "delete");
            filter = MongoStringComparison.Checked(Data.Expressions.NullOrderingFold.Rewrite(filter))!;   // TASK-867, after the guard
            if (Collection == null) return;

            if (Session != null)
                Collection.DeleteMany(Session, filter, MongoCollation.Delete);
            else
                Collection.DeleteMany(filter, MongoCollation.Delete);
        }

        /// <inheritdoc />
        public override void Update(Expression<Func<T, bool>> filter, Data.Stores.PropertyUpdate<T> updates)
        {
            filter = Data.Expressions.SpanContains.Rewrite(filter)!;   // TASK-218 — see ReadCore
            // SH-M023 — see Delete.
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
                Collection.UpdateMany(Session, filter, combined, MongoCollation.Update);
            else
                Collection.UpdateMany(filter, combined, MongoCollation.Update);
        }

        #endregion

        #region Change Streams

        /// <summary>
        /// Watches the collection for changes and yields change events as they arrive.
        /// This is a blocking operation. Requires a MongoDB replica set or sharded cluster.
        /// </summary>
        /// <param name="options">Optional change stream configuration.</param>
        /// <returns>An enumerable of change stream events.</returns>
        public IEnumerable<ChangeStreamEvent<T>> Watch(ChangeStreams.ChangeStreamOptions? options = null)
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

            using var cursor = Collection.Watch(driverOptions);

            while (cursor.MoveNext())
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

        /// <summary>
        /// Executes an aggregation query using MongoDB aggregation pipeline.
        /// </summary>
        public IReadOnlyList<Data.Stores.AggregateResult> Aggregate(Data.Stores.AggregateQuery<T> query)
        {
            query.ThrowIfStringOrderNotOrdinal($"MongoDB aggregate of {typeof(T).Name}");   // TASK-907: before any data
            EnsureInitialized();   // TASK-1003: the TASK-812 gate, as every read; this answered an empty list on an unconfigured store.

            // TASK-909: the simple collation, so a collection created with a default collation groups, matches and takes a
            // string $min / $max as the in-memory aggregation does (measured: it followed the collection's collation).
            var pipeline = Aggregate().WithCollation(Collation.Simple);

            if (query.Filter != null)
                pipeline.Match(query.Filter);

            var (groupDoc, projection) = StoreAggregationHelper.BuildGroupStage(query);
            pipeline.Group(groupDoc);
            pipeline.Project(projection);

            var bsonResults = pipeline.ToList();
            return StoreAggregationHelper.ReadResults(query, bsonResults);   // TASK-886
        }

        #endregion
    }
}
