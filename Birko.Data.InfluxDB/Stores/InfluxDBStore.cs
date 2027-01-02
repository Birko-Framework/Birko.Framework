using InfluxDB.Client.Api.Domain;
using InfluxDB.Client.Writes;
using System;
using Birko.Data.Stores;
using Birko.Data.Exceptions;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Threading;

namespace Birko.Data.InfluxDB.Stores
{
    /// <summary>
    /// Synchronous InfluxDB data store for CRUD and bulk operations.
    /// </summary>
    /// <typeparam name="T">The type of entity, must inherit from <see cref="Models.AbstractModel"/>.</typeparam>
    public class InfluxDBStore<T> : Data.Stores.AbstractBulkStore<T>, Data.Stores.ISettingsStore<Settings>, Data.Stores.ISettingsStore<Birko.Configuration.ISettings>, Data.Stores.IAggregatableStore<T>, System.IDisposable
        where T : Models.AbstractModel
    {
        /// <summary>
        /// Gets the InfluxDB client.
        /// </summary>
        public InfluxDB.InfluxDBClient? Client { get; private set; }

        /// <summary>
        /// The settings for this store.
        /// </summary>
        protected Settings? _settings = null;

        /// <summary>
        /// Gets the measurement name for this entity type.
        /// </summary>
        protected virtual string MeasurementName => typeof(T).Name;

        /// <summary>
        /// Initializes a new instance of the InfluxDBStore class.
        /// </summary>
        public InfluxDBStore()
        {
        }

        /// <summary>
        /// Sets the connection settings.
        /// </summary>
        /// <param name="settings">The InfluxDB settings to use.</param>
        public virtual void SetSettings(Settings settings)
        {
            _settings = settings;
            // Dispose any previous client before replacing it (CR-H049: repeated SetSettings leaked
            // the prior connection's HttpClient/sockets).
            Client?.Dispose();
            Client = new InfluxDB.InfluxDBClient(settings);
        }

        /// <summary>
        /// Disposes the owned InfluxDB client (an IDisposable holding an HttpClient) — the store
        /// owned it but never released it (CR-H049).
        /// </summary>
        public void Dispose()
        {
            Client?.Dispose();
            Client = null;
            System.GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Sets the connection settings via the ISettings interface.
        /// </summary>
        /// <param name="settings">The settings to use.</param>
        public virtual void SetSettings(Birko.Configuration.ISettings settings)
        {
            if (settings is Settings influxSettings)
            {
                SetSettings(influxSettings);
            }
        }

        /// <inheritdoc />
        protected override void InitCore()
        {
            // TASK-1180: an invalid layout declaration is refused here, by name (EPIC-026 builds every operation on the layout).
            InfluxPointLayout.For(typeof(T));
            // TASK-812: every public operation passes through Init first, so a store that was never configured refuses here (reads too: an empty answer from a store that cannot look is a false one), as the SQL stores do (TASK-170).
            if (Client == null || _settings == null)
                throw new InvalidOperationException(
                    $"{GetType().Name} has no InfluxDB client: call SetSettings with the store's settings first.");
            if (Client == null || _settings == null) return;

            try
            {
                // TASK-914: through the retry wrapper, as the async store (a timeout is a TimeoutException, and retried).
                ExecuteWithRetry(() =>
                {
                    var bucketsApi = Client.GetBucketsApi();
                    var bucket = bucketsApi.FindBucketByNameAsync(_settings.Bucket).GetAwaiter().GetResult();
                    if (bucket == null)
                    {
                        var orgsApi = Client.GetOrganizationsApi();
                        var orgs = orgsApi.FindOrganizationsAsync(org: _settings.Organization).GetAwaiter().GetResult();
                        var org = orgs.FirstOrDefault();
                        if (org != null)
                        {
                            bucketsApi.CreateBucketAsync(_settings.Bucket, org.Id).GetAwaiter().GetResult();
                        }
                    }
                });
            }
            catch (Exception ex) when (ex is not OperationCanceledException)   // TASK-720: a cancellation stays one
            {
                throw new InvalidOperationException($"Failed to initialize InfluxDB bucket '{_settings.Bucket}'", ex);
            }
        }

        /// <inheritdoc />
        protected override void DestroyCore()
        {
            if (Client == null || _settings == null) return;

            try
            {
                var bucketsApi = Client.GetBucketsApi();
                var bucket = bucketsApi.FindBucketByNameAsync(_settings.Bucket).GetAwaiter().GetResult();
                if (bucket != null)
                {
                    bucketsApi.DeleteBucketAsync(bucket).GetAwaiter().GetResult();
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)   // TASK-720: a cancellation stays one
            {
                throw new InvalidOperationException($"Failed to destroy InfluxDB bucket '{_settings.Bucket}'", ex);
            }
        }

        /// <inheritdoc />
        public override T? Read(Guid guid)
        {
            // TASK-720: this overrides the public wrapper, so it runs the lazy-init gate itself; it skipped it (measured).
            EnsureInitialized();
            if (Client == null || _settings == null) return null;

            var flux = InfluxReadPlan.ReadById<T>(_settings.Bucket, MeasurementName, guid);   // TASK-1182

            try
            {
                return ExecuteWithRetry(() =>
                {
                    var queryApi = Client.GetQueryApi();
                    var records = queryApi.QueryAsync(flux, _settings.Organization).GetAwaiter().GetResult();
                    if (records != null && records.Count > 0 && records[0].Records.Count > 0)
                    {
                        return MapRecordToModel(records[0].Records.Last());
                    }
                    return null;
                });
            }
            catch (Exception ex) when (ex is not OperationCanceledException)   // TASK-720: a cancellation stays one
            {
                throw new InvalidOperationException($"Failed to read from InfluxDB. Guid: {guid}", ex);
            }
        }

        /// <inheritdoc />
        protected override T? ReadCore(Expression<Func<T, bool>>? filter = null)
        {
            if (Client == null || _settings == null) return null;

            var flux = InfluxReadPlan.ReadFirst<T>(_settings.Bucket, MeasurementName);   // TASK-1182

            try
            {
                return ExecuteWithRetry(() =>
                {
                    var queryApi = Client.GetQueryApi();
                    var records = queryApi.QueryAsync(flux, _settings.Organization).GetAwaiter().GetResult();
                    if (records != null && records.Count > 0)
                    {
                        // TASK-1187: every table, not only the first (a series of its own per entity in the original layout).
                        var items = records.SelectMany(table => table.Records).Select(r => MapRecordToModel(r)).Where(x => x != null)!;
                        if (filter != null)
                        {
                            var compiled = filter.Compile();
                            return items.FirstOrDefault(x => x != null && compiled(x));
                        }
                        return items.FirstOrDefault();
                    }
                    return null;
                });
            }
            catch (Exception ex) when (ex is not OperationCanceledException)   // TASK-720: a cancellation stays one
            {
                throw new InvalidOperationException($"Failed to read from InfluxDB", ex);
            }
        }

        /// <inheritdoc />
        protected override long CountCore(Expression<Func<T, bool>>? filter = null)
        {
            if (Client == null || _settings == null) return 0;

            if (filter != null)
            {
                // Filter requires in-memory evaluation since Flux can't translate C# expressions
                return Read(filter, null, null, null).Count();
            }

            var flux = InfluxReadPlan.Count<T>(_settings.Bucket, MeasurementName);   // TASK-1182

            try
            {
                return ExecuteWithRetry(() =>
                {
                    var queryApi = Client.GetQueryApi();
                    var records = queryApi.QueryAsync(flux, _settings.Organization).GetAwaiter().GetResult();
                    if (records != null && records.Count > 0 && records[0].Records.Count > 0)
                    {
                        var countValue = records[0].Records[0].GetValue();
                        if (countValue != null)
                        {
                            return Convert.ToInt64(countValue);
                        }
                    }
                    return 0L;
                });
            }
            catch (Exception ex) when (ex is not OperationCanceledException)   // TASK-720: a cancellation stays one
            {
                throw new InvalidOperationException($"Failed to count in InfluxDB", ex);
            }
        }

        /// <inheritdoc />
        protected override Guid CreateCore(T data, Data.Stores.StoreDataDelegate<T>? storeDelegate = null)
        {
            if (Client == null || _settings == null || data == null) return Guid.Empty;

            data.EnsureGuid();
            data = StoreDelegates.Apply(storeDelegate, data);
            var point = ModelToPoint(data); // TASK-1181: a point that cannot be built is refused as itself, not as a failed write

            try
            {
                ExecuteWithRetry(() =>
                {
                    using (var writeApi = Client.GetWriteApi())
                    {
                        writeApi.WritePoint(point, _settings.Bucket, _settings.Organization);
                    }
                });
            }
            catch (Exception ex) when (ex is not OperationCanceledException)   // TASK-720: a cancellation stays one
            {
                throw new InvalidOperationException($"Failed to create in InfluxDB. Guid: {data.Guid}", ex);
            }

            return data.Guid.Value;
        }

        /// <inheritdoc />
        /// <remarks>
        /// TASK-555: unlike every other provider, an update of a Guid that is not stored does not throw
        /// <c>EntityNotFoundException</c> — it writes the point. InfluxDB has no update: a point overwrites by series key
        /// and time, so a write reports no matched count, and detecting the miss would cost a query on every write (the
        /// contract forbids a pre-read). The write is applied, never lost, so <c>Save</c>'s upsert holds here too.
        /// That is the original layout. The opt-in layout (TASK-1183) reads the stored point, which it needs to replace, so an
        /// unstored Guid there throws <c>EntityNotFoundException</c> as on every other provider.
        /// </remarks>
        protected override void UpdateCore(T data, Data.Stores.StoreDataDelegate<T>? storeDelegate = null)
        {
            if (Client == null || _settings == null || data == null || data.Guid == null || data.Guid == Guid.Empty) return;

            data = StoreDelegates.Apply(storeDelegate, data);
            if (Declared)   // TASK-1183: an id that is not stored is reported, as on every backend
            {
                ReplacePoint(data, FindStored(data.Guid!.Value) ?? throw new EntityNotFoundException(typeof(T), data.Guid));
                return;
            }

            try
            {
                var point = ModelToPoint(data);
                ExecuteWithRetry(() =>
                {
                    using (var writeApi = Client.GetWriteApi())
                    {
                        writeApi.WritePoint(point, _settings.Bucket, _settings.Organization);
                    }
                });
            }
            catch (Exception ex) when (ex is not OperationCanceledException)   // TASK-720: a cancellation stays one
            {
                throw new InvalidOperationException($"Failed to update in InfluxDB. Guid: {data.Guid}", ex);
            }
        }

        /// <inheritdoc />
        protected override void DeleteCore(T data)
        {
            if (Client == null || _settings == null || data == null || data.Guid == null || data.Guid == Guid.Empty) return;
            if (Declared) { DeleteDeclared(data.Guid.Value); return; }   // TASK-1183

            try
            {
                ExecuteWithRetry(() =>
                {
                    var deleteApi = Client.GetDeleteApi();
                    var predicate = $"_measurement=\"{MeasurementName}\" AND Guid=\"{data.Guid}\"";
                    deleteApi.Delete(
                        DateTime.UnixEpoch,
                        DateTime.UtcNow.AddYears(1),
                        predicate,
                        _settings.Bucket,
                        _settings.Organization).GetAwaiter().GetResult();
                });
            }
            catch (Exception ex) when (ex is not OperationCanceledException)   // TASK-720: a cancellation stays one
            {
                throw new InvalidOperationException($"Failed to delete from InfluxDB. Guid: {data.Guid}", ex);
            }
        }

        #region Bulk Operations (IBulkStore<T>)

        /// <inheritdoc />
        protected override IEnumerable<T> ReadCore(Expression<Func<T, bool>>? filter = null, Data.Stores.OrderBy<T>? orderBy = null, int? limit = null, int? offset = null)
        {
            if (Client == null || _settings == null) return Enumerable.Empty<T>();

            // TASK-720: the server runs only its share of the read; see InfluxReadPlan.
            var flux = InfluxReadPlan.Flux(_settings.Bucket, MeasurementName, filter, orderBy, limit, offset);

            try
            {
                return ExecuteWithRetry(() =>
                {
                    var queryApi = Client.GetQueryApi();
                    var records = queryApi.QueryAsync(flux, _settings.Organization).GetAwaiter().GetResult();
                    var items = new List<T>();
                    if (records != null)
                    {
                        foreach (var table in records)
                        {
                            foreach (var record in table.Records)
                            {
                                var model = MapRecordToModel(record);
                                if (model != null)
                                {
                                    items.Add(model);
                                }
                            }
                        }
                    }

                    return InfluxReadPlan.Finish(items, filter, orderBy, limit, offset);
                });
            }
            catch (Exception ex) when (ex is not OperationCanceledException)   // TASK-720: a cancellation stays one
            {
                throw new InvalidOperationException($"Failed to read bulk from InfluxDB", ex);
            }
        }

        /// <inheritdoc />
        protected override void CreateCore(IEnumerable<T> data, Data.Stores.StoreDataDelegate<T>? storeDelegate = null)
        {
            if (Client == null || _settings == null || data == null) return;

            var itemsToCreate = data.Where(x => x != null).ToList();
            if (itemsToCreate.Count == 0) return;

            var points = new List<PointData>();
            for (var itemIndex = 0; itemIndex < itemsToCreate.Count; itemIndex++)
            {
                var item = itemsToCreate[itemIndex];
                item.EnsureGuid();
                item = StoreDelegates.Apply(storeDelegate, item);
                itemsToCreate[itemIndex] = item; // the list is what gets persisted
                points.Add(ModelToPoint(item));
            }
            // TASK-1181: two items that would be one point are refused before anything is written.
            InfluxPoints.RequireDistinctPoints(itemsToCreate);

            try
            {
                ExecuteWithRetry(() =>
                {
                    using (var writeApi = Client.GetWriteApi())
                    {
                        writeApi.WritePoints(points, _settings.Bucket, _settings.Organization);
                    }
                });
            }
            catch (Exception ex) when (ex is not OperationCanceledException)   // TASK-720: a cancellation stays one
            {
                throw new InvalidOperationException($"Failed to bulk create in InfluxDB", ex);
            }
        }

        /// <inheritdoc />
        protected override void UpdateCore(IEnumerable<T> data, Data.Stores.StoreDataDelegate<T>? storeDelegate = null)
        {
            if (Client == null || _settings == null || data == null) return;

            var itemsToUpdate = data.Where(x => x != null && x.Guid != null && x.Guid != Guid.Empty).ToList();
            if (itemsToUpdate.Count == 0) return;

            var points = new List<PointData>();
            for (var itemIndex = 0; itemIndex < itemsToUpdate.Count; itemIndex++)
            {
                var item = itemsToUpdate[itemIndex];
                item = StoreDelegates.Apply(storeDelegate, item);
                itemsToUpdate[itemIndex] = item; // the list is what gets persisted
                points.Add(ModelToPoint(item));
            }
            if (Declared)   // TASK-1183: the stored entities are updated, then the missing ones are named
            {
                InfluxPoints.RequireDistinctPoints(itemsToUpdate);
                var missing = new List<Guid>();
                foreach (var item in itemsToUpdate)
                {
                    var stored = FindStored(item.Guid!.Value);
                    if (stored == null) missing.Add(item.Guid.Value);
                    else ReplacePoint(item, stored);
                }
                if (missing.Count > 0) throw new EntityNotFoundException(typeof(T), missing);
                return;
            }

            try
            {
                ExecuteWithRetry(() =>
                {
                    using (var writeApi = Client.GetWriteApi())
                    {
                        writeApi.WritePoints(points, _settings.Bucket, _settings.Organization);
                    }
                });
            }
            catch (Exception ex) when (ex is not OperationCanceledException)   // TASK-720: a cancellation stays one
            {
                throw new InvalidOperationException($"Failed to bulk update in InfluxDB", ex);
            }
        }

        /// <inheritdoc />
        protected override void DeleteCore(IEnumerable<T> data)
        {
            if (Client == null || _settings == null || data == null) return;

            var guids = data
                .Where(x => x != null && x.Guid != null && x.Guid != Guid.Empty)
                .Select(x => x.Guid!.Value)
                .ToList();

            if (guids.Count == 0) return;
            if (Declared) { foreach (var guid in guids) DeleteDeclared(guid); return; }   // TASK-1183

            try
            {
                ExecuteWithRetry(() =>
                {
                    var deleteApi = Client.GetDeleteApi();
                    foreach (var guid in guids)
                    {
                        var predicate = $"_measurement=\"{MeasurementName}\" AND Guid=\"{guid}\"";
                        deleteApi.Delete(
                            DateTime.UnixEpoch,
                            DateTime.UtcNow.AddYears(1),
                            predicate,
                            _settings.Bucket,
                            _settings.Organization).GetAwaiter().GetResult();
                    }
                });
            }
            catch (Exception ex) when (ex is not OperationCanceledException)   // TASK-720: a cancellation stays one
            {
                throw new InvalidOperationException($"Failed to bulk delete from InfluxDB", ex);
            }
        }

        #endregion

        #region Retry

        /// <summary>
        /// Executes an action with retry logic for transient InfluxDB failures.
        /// </summary>
        protected void ExecuteWithRetry(Action action) => ExecuteWithRetry<bool>(() => { action(); return true; });

        /// <summary>
        /// Executes a function with retry logic for transient InfluxDB failures.
        /// </summary>
        /// <remarks>TASK-914: as <see cref="AsyncInfluxDBStore{T}"/>: with no caller token here, a cancellation in the chain is
        /// the client's timeout, rethrown as a <see cref="TimeoutException"/> and retried by the policy.</remarks>
        protected TResult ExecuteWithRetry<TResult>(Func<TResult> action)
        {
            TResult Timed()
            {
                try { return action(); }
                catch (Exception ex) when (_settings?.AsTimeout(ex) is { } timeout) { throw timeout; }
            }

            if (_settings == null || _settings.RetryPolicy.MaxRetries <= 0)
            {
                return Timed();
            }

            var policy = _settings.RetryPolicy;
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    return Timed();
                }
                catch (Exception ex) when (attempt < policy.MaxRetries && _settings.IsTransientException(ex))
                {
                    Thread.Sleep(policy.GetDelay(attempt + 1));
                }
            }
        }

        #endregion

        #region Helper Methods

        // TASK-1183: the opt-in layout's update and delete. Its id is a field, and a Flux delete predicate names only tags and
        // time, so the stored point is found by id first, then replaced or deleted by its key (time and present tags).
        private bool Declared => !InfluxPointLayout.For(typeof(T)).PerEntitySeries;

        private InfluxPoints.Key? FindStored(Guid guid)
        {
            var flux = InfluxReadPlan.ReadById<T>(_settings!.Bucket, MeasurementName, guid);
            var tables = ExecuteWithRetry(() => Client!.GetQueryApi().QueryAsync(flux, _settings.Organization).GetAwaiter().GetResult());
            var record = tables?.SelectMany(table => table.Records).LastOrDefault();
            return record == null ? null : InfluxPoints.KeyOf<T>(record);
        }

        private void RequireOnlyPoint(InfluxPoints.Key key, Guid guid)
        {
            if (InfluxPoints.IsExact<T>(key)) return;
            var flux = InfluxPoints.IdsUnderKey(_settings!.Bucket, MeasurementName, key);
            var tables = ExecuteWithRetry(() => Client!.GetQueryApi().QueryAsync(flux, _settings.Organization).GetAwaiter().GetResult());
            InfluxPoints.RequireOnly<T>(key, guid, tables?.SelectMany(t => t.Records).Select(r => r.GetValue()?.ToString()));
        }

        private void DeletePoint(InfluxPoints.Key key)
            => ExecuteWithRetry(() => Client!.GetDeleteApi()
                .Delete(key.Time, key.Time, InfluxPoints.DeletePredicate(MeasurementName, key), _settings!.Bucket, _settings.Organization)
                .GetAwaiter().GetResult());

        private void WriteOne(PointData point)
            => ExecuteWithRetry(() =>
            {
                using var writeApi = Client!.GetWriteApi();
                writeApi.WritePoint(point, _settings!.Bucket, _settings.Organization);
            });

        private void ReplacePoint(T item, InfluxPoints.Key stored)
        {
            var point = ModelToPoint(item);
            var key = InfluxPoints.KeyOf(item);
            if (key.SameAs(stored)) { WriteOne(point); return; }
            RequireOnlyPoint(stored, item.Guid!.Value);
            // The old point goes after the new one is written, so a failure leaves the entity twice, never lost; unless the old
            // key's delete would remove the new point too, which is only the case when the time and every old tag are kept.
            if (stored.Covers(key)) { DeletePoint(stored); WriteOne(point); }
            else { WriteOne(point); DeletePoint(stored); }
        }

        private void DeleteDeclared(Guid guid)
        {
            var stored = FindStored(guid);
            if (stored == null) return;   // a key that is not stored is a no-op, as on every backend
            RequireOnlyPoint(stored, guid);
            DeletePoint(stored);
        }


        /// <summary>
        /// Converts a model to an InfluxDB point.
        /// </summary>
        /// <param name="model">The model to convert.</param>
        /// <returns>An InfluxDB point data.</returns>
        protected virtual PointData ModelToPoint(T model) => InfluxPoints.ToPoint(model, MeasurementName);

        /// <summary>
        /// Maps an InfluxDB FluxRecord back to a model instance.
        /// </summary>
        /// <param name="record">The flux record to map.</param>
        /// <returns>The mapped model instance, or null if mapping fails.</returns>
        protected virtual T? MapRecordToModel(global::InfluxDB.Client.Core.Flux.Domain.FluxRecord record)
        {
            try
            {
                return InfluxRecords.ToModel<T>(record);   // TASK-1182: the one reader, in the model's layout
            }
            catch (Exception ex)
            {
                // CR-L122: the per-property skip stays inside the reader, but a structural failure (constructor/reflection)
                // is surfaced instead of silently returning null — otherwise, combined with the bulk read's Where(model != null),
                // corrupt or schema-mismatched rows vanished with no signal and masked real round-trip bugs.
                throw new InvalidOperationException($"Failed to map InfluxDB record to {typeof(T).Name}.", ex);
            }
        }

        #endregion

        #region Aggregation

        /// <summary>
        /// Executes a synchronous aggregation query by reading data and aggregating in memory.
        /// For native Flux aggregation, use the async store.
        /// </summary>
        public IReadOnlyList<Data.Stores.AggregateResult> Aggregate(Data.Stores.AggregateQuery<T> query)
        {
            EnsureInitialized();   // TASK-1003: the TASK-812 gate, as every read; this answered an empty list on an unconfigured store.

            // TASK-1188: the opt-in layout's queries proven exact run as Flux; every other query aggregates in memory.
            var plan = InfluxNativeAggregate.Plan(_settings!.Bucket, MeasurementName, query);
            if (plan != null)
            {
                var answers = plan.Select(step => (step, (IReadOnlyList<global::InfluxDB.Client.Core.Flux.Domain.FluxRecord>)ExecuteWithRetry(
                        () => Client!.GetQueryApi().QueryAsync(step.Flux, _settings.Organization).GetAwaiter().GetResult())
                    .SelectMany(table => table.Records).ToList())).ToList();
                return InfluxNativeAggregate.Assemble(query, answers);
            }

            var data = Read(query.Filter, null, null, null);
            return Data.Stores.AggregateHelper.LinqAggregate(data, query);
        }

        #endregion
    }
}
