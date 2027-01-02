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
using System.Threading.Tasks;

namespace Birko.Data.InfluxDB.Stores
{
    /// <summary>
    /// Async InfluxDB data store for CRUD and bulk operations.
    /// </summary>
    /// <typeparam name="T">The type of entity, must inherit from <see cref="Models.AbstractModel"/>.</typeparam>
    /// <remarks>
    /// CR-L124: this store implements the entity-collection <c>*Core</c> overrides only; the filter-based
    /// bulk <c>Update(filter, PropertyUpdate)</c>/<c>Delete(filter)</c> fall back to the base in-memory path.
    /// InfluxDB has no native update-by-predicate (points are immutable; an "update" is a re-write of the
    /// whole point), so filter-based Update must stay on the fallback. A native filter-based Delete is
    /// feasible via the InfluxDB delete-predicate API (already used by <c>DeleteCoreAsync</c>), but requires
    /// translating an arbitrary expression tree into an InfluxDB delete predicate and can only be verified
    /// against a live server — deferred as an enhancement; the base fallback is correct meanwhile.
    /// </remarks>
    public class AsyncInfluxDBStore<T> : Data.Stores.AbstractAsyncBulkStore<T>, Data.Stores.ISettingsStore<Settings>, Data.Stores.ISettingsStore<Birko.Configuration.ISettings>, Data.Stores.IAsyncAggregatableStore<T>, System.IDisposable
        where T : Data.Models.AbstractModel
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
        /// Gets the settings this store was configured with (Bucket/Organization/Token).
        /// Exposed so collaborators (e.g. <see cref="UnitOfWork.InfluxDbUnitOfWork"/>) can read the
        /// bucket/organization without reflecting the private field (CR-L123).
        /// </summary>
        public Settings? Settings => _settings;

        /// <summary>
        /// Gets the measurement name for this entity type.
        /// </summary>
        protected virtual string MeasurementName => typeof(T).Name;

        /// <summary>
        /// Initializes a new instance of the AsyncInfluxDBStore class.
        /// </summary>
        public AsyncInfluxDBStore()
        {
        }

        /// <summary>
        /// Sets the connection settings.
        /// </summary>
        /// <param name="settings">The InfluxDB settings to use.</param>
        public virtual void SetSettings(Settings settings)
        {
            if (settings != null)
            {
                _settings = settings;
                // Dispose any previous client before replacing it — otherwise repeated SetSettings
                // calls leak the prior connection's HttpClient/sockets (CR-H049).
                Client?.Dispose();
                Client = new InfluxDB.InfluxDBClient(settings);
            }
        }

        /// <summary>
        /// Disposes the owned InfluxDB client (an IDisposable holding an HttpClient). The store
        /// itself owned the client but never released it (CR-H049).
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
        public override async Task<T?> ReadAsync(Guid guid, CancellationToken ct = default)
        {
            // TASK-720: this overrides the public wrapper, so it runs the lazy-init and cancellation gate itself; it skipped
            // it (measured).
            await EnsureInitializedAsync(ct);
            if (Client == null || _settings == null)
            {
                return null;
            }

            var flux = InfluxReadPlan.ReadById<T>(_settings.Bucket, MeasurementName, guid);   // TASK-1182

            try
            {
                return await ExecuteWithRetryAsync(async () =>
                {
                    var queryApi = Client.GetQueryApi();
                    var records = await queryApi.QueryAsync(flux, _settings.Organization, ct);
                    if (records != null && records.Count > 0 && records[0].Records.Count > 0)
                    {
                        return MapRecordToModel(records[0].Records.Last());
                    }
                    return null;
                }, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)   // TASK-720: a cancellation stays one
            {
                throw new InvalidOperationException($"Failed to read from InfluxDB. Guid: {guid}", ex);
            }
        }

        /// <inheritdoc />
        protected override async Task<T?> ReadCoreAsync(Expression<Func<T, bool>>? filter = null, CancellationToken ct = default)
        {
            if (Client == null || _settings == null)
            {
                return null;
            }

            var flux = InfluxReadPlan.ReadFirst<T>(_settings.Bucket, MeasurementName);   // TASK-1182

            try
            {
                return await ExecuteWithRetryAsync(async () =>
                {
                    var queryApi = Client.GetQueryApi();
                    var records = await queryApi.QueryAsync(flux, _settings.Organization, ct);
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
                }, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)   // TASK-720: a cancellation stays one
            {
                throw new InvalidOperationException($"Failed to read from InfluxDB", ex);
            }
        }

        /// <inheritdoc />
        protected override async Task<long> CountCoreAsync(Expression<Func<T, bool>>? filter = null, CancellationToken ct = default)
        {
            if (Client == null || _settings == null)
            {
                return 0;
            }

            if (filter != null)
            {
                // Filter requires in-memory evaluation since Flux can't translate C# expressions
                var items = await ReadAsync(filter, null, null, null, ct);
                return items.Count();
            }

            var flux = InfluxReadPlan.Count<T>(_settings.Bucket, MeasurementName);   // TASK-1182

            try
            {
                return await ExecuteWithRetryAsync(async () =>
                {
                    var queryApi = Client.GetQueryApi();
                    var records = await queryApi.QueryAsync(flux, _settings.Organization, ct);
                    if (records != null && records.Count > 0 && records[0].Records.Count > 0)
                    {
                        var countValue = records[0].Records[0].GetValue();
                        if (countValue != null)
                        {
                            return Convert.ToInt64(countValue);
                        }
                    }
                    return 0L;
                }, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)   // TASK-720: a cancellation stays one
            {
                throw new InvalidOperationException($"Failed to count in InfluxDB", ex);
            }
        }

        /// <inheritdoc />
        protected override async Task<Guid> CreateCoreAsync(T data, Data.Stores.StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
        {
            if (Client == null || _settings == null || data == null)
            {
                return Guid.Empty;
            }

            data.EnsureGuid();
            data = StoreDelegates.Apply(storeDelegate, data);
            var point = ModelToPoint(data); // TASK-1181: a point that cannot be built is refused as itself, not as a failed write

            try
            {
                await ExecuteWithRetryAsync(async () =>
                {
                    var writeApi = Client.GetWriteApiAsync();
                    await writeApi.WritePointAsync(point, _settings.Bucket, _settings.Organization, ct);
                }, ct);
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
        protected override async Task UpdateCoreAsync(T data, Data.Stores.StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
        {
            if (Client == null || _settings == null || data == null || data.Guid == null || data.Guid == Guid.Empty)
            {
                return;
            }

            data = StoreDelegates.Apply(storeDelegate, data);
            if (Declared)   // TASK-1183: an id that is not stored is reported, as on every backend
            {
                var stored = await FindStoredAsync(data.Guid!.Value, ct) ?? throw new EntityNotFoundException(typeof(T), data.Guid);
                await ReplacePointAsync(data, stored, ct);
                return;
            }

            try
            {
                var point = ModelToPoint(data);
                await ExecuteWithRetryAsync(async () =>
                {
                    var writeApi = Client.GetWriteApiAsync();
                    await writeApi.WritePointAsync(point, _settings.Bucket, _settings.Organization, ct);
                }, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)   // TASK-720: a cancellation stays one
            {
                throw new InvalidOperationException($"Failed to update in InfluxDB. Guid: {data.Guid}", ex);
            }
        }

        /// <inheritdoc />
        protected override async Task DeleteCoreAsync(T data, CancellationToken ct = default)
        {
            if (Client == null || _settings == null || data == null || data.Guid == null || data.Guid == Guid.Empty)
            {
                return;
            }
            if (Declared) { await DeleteDeclaredAsync(data.Guid.Value, ct); return; }   // TASK-1183

            try
            {
                await ExecuteWithRetryAsync(async () =>
                {
                    var deleteApi = Client.GetDeleteApi();
                    var predicate = $"_measurement=\"{MeasurementName}\" AND Guid=\"{data.Guid}\"";
                    await deleteApi.Delete(
                        DateTime.UnixEpoch,
                        DateTime.UtcNow.AddYears(1),
                        predicate,
                        _settings.Bucket,
                        _settings.Organization,
                        ct);
                }, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)   // TASK-720: a cancellation stays one
            {
                throw new InvalidOperationException($"Failed to delete from InfluxDB. Guid: {data.Guid}", ex);
            }
        }

        /// <inheritdoc />
        public override async Task<Guid> SaveAsync(T data, Data.Stores.StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
        {
            if (Client == null || _settings == null || data == null)
            {
                return await Task.FromResult(Guid.Empty);
            }

            if (data.Guid == null || data.Guid == Guid.Empty)
            {
                await CreateAsync(data, storeDelegate, ct);
            }
            else
            {
                // CR-M094: route through UpdateAsync (like the create branch uses CreateAsync) so the
                // update observes EnsureInitializedAsync + ExecuteWithRetryAsync. The old inline
                // WritePointAsync skipped both — a Save-update on a not-yet-initialized store could
                // target a missing bucket and lost the transient-failure retry every other path has.
                try
                {
                    await UpdateAsync(data, storeDelegate, ct);
                }
                catch (Birko.Data.Exceptions.EntityNotFoundException)
                {
                    // TASK-1183: the opt-in layout reports an update miss; Save creates it under the caller's Guid (SH-M309).
                    await CreateAsync(data, storeDelegate, ct);
                }
            }

            return data.Guid ?? Guid.Empty;
        }

        /// <inheritdoc />
        protected override async Task InitCoreAsync(CancellationToken ct = default)
        {
            // TASK-1180: an invalid layout declaration is refused here, by name (EPIC-026 builds every operation on the layout).
            InfluxPointLayout.For(typeof(T));
            // TASK-812: every public operation passes through Init first, so a store that was never configured refuses here (reads too: an empty answer from a store that cannot look is a false one), as the SQL stores do (TASK-170).
            if (Client == null || _settings == null)
                throw new InvalidOperationException(
                    $"{GetType().Name} has no InfluxDB client: call SetSettings with the store's settings first.");
            if (Client == null || _settings == null)
            {
                return;
            }

            try
            {
                // TASK-914: through the retry wrapper, so a timeout here is a TimeoutException and the policy retries it. Re-running
                // it finds a bucket a timed-out create made.
                await ExecuteWithRetryAsync(async () =>
                {
                    var bucketsApi = Client.GetBucketsApi();
                    var bucket = await bucketsApi.FindBucketByNameAsync(_settings.Bucket, ct);
                    if (bucket == null)
                    {
                        var orgsApi = Client.GetOrganizationsApi();
                        var orgs = await orgsApi.FindOrganizationsAsync(org: _settings.Organization, cancellationToken: ct);
                        var org = orgs.FirstOrDefault();
                        if (org != null)
                        {
                            await bucketsApi.CreateBucketAsync(_settings.Bucket, org.Id, ct);
                        }
                    }
                }, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)   // TASK-720: a cancellation stays one
            {
                throw new InvalidOperationException($"Failed to initialize InfluxDB bucket '{_settings.Bucket}'", ex);
            }
        }

        /// <inheritdoc />
        protected override async Task DestroyCoreAsync(CancellationToken ct = default)
        {
            if (Client == null || _settings == null)
            {
                return;
            }

            try
            {
                var bucketsApi = Client.GetBucketsApi();
                var bucket = await bucketsApi.FindBucketByNameAsync(_settings.Bucket, ct);
                if (bucket != null)
                {
                    await bucketsApi.DeleteBucketAsync(bucket, ct);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)   // TASK-720: a cancellation stays one
            {
                throw new InvalidOperationException($"Failed to destroy InfluxDB bucket '{_settings.Bucket}'", ex);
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
            if (Client == null || _settings == null)
            {
                return await Task.FromResult(Enumerable.Empty<T>());
            }

            // TASK-720: the server runs only its share of the read; see InfluxReadPlan.
            var flux = InfluxReadPlan.Flux(_settings.Bucket, MeasurementName, filter, orderBy, limit, offset);

            try
            {
                return await ExecuteWithRetryAsync(async () =>
                {
                    var queryApi = Client.GetQueryApi();
                    var records = await queryApi.QueryAsync(flux, _settings.Organization, ct);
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
                }, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)   // TASK-720: a cancellation stays one
            {
                throw new InvalidOperationException($"Failed to read bulk from InfluxDB", ex);
            }
        }

        /// <inheritdoc />
        protected override async Task CreateCoreAsync(
            IEnumerable<T> data,
            Data.Stores.StoreDataDelegate<T>? storeDelegate = null,
            CancellationToken ct = default)
        {
            if (Client == null || _settings == null || data == null)
            {
                return;
            }

            var itemsToCreate = data.Where(x => x != null).ToList();
            if (itemsToCreate.Count == 0)
            {
                return;
            }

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
                await ExecuteWithRetryAsync(async () =>
                {
                    var writeApi = Client.GetWriteApiAsync();
                    await writeApi.WritePointsAsync(points, _settings.Bucket, _settings.Organization, ct);
                }, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)   // TASK-720: a cancellation stays one
            {
                throw new InvalidOperationException($"Failed to bulk create in InfluxDB", ex);
            }
        }

        /// <inheritdoc />
        protected override async Task UpdateCoreAsync(
            IEnumerable<T> data,
            Data.Stores.StoreDataDelegate<T>? storeDelegate = null,
            CancellationToken ct = default)
        {
            if (Client == null || _settings == null || data == null)
            {
                return;
            }

            var itemsToUpdate = data.Where(x => x != null && x.Guid != null && x.Guid != Guid.Empty).ToList();
            if (itemsToUpdate.Count == 0)
            {
                return;
            }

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
                    var stored = await FindStoredAsync(item.Guid!.Value, ct);
                    if (stored == null) missing.Add(item.Guid.Value);
                    else await ReplacePointAsync(item, stored, ct);
                }
                if (missing.Count > 0) throw new EntityNotFoundException(typeof(T), missing);
                return;
            }

            try
            {
                await ExecuteWithRetryAsync(async () =>
                {
                    var writeApi = Client.GetWriteApiAsync();
                    await writeApi.WritePointsAsync(points, _settings.Bucket, _settings.Organization, ct);
                }, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)   // TASK-720: a cancellation stays one
            {
                throw new InvalidOperationException($"Failed to bulk update in InfluxDB", ex);
            }
        }

        /// <inheritdoc />
        protected override async Task DeleteCoreAsync(IEnumerable<T> data, CancellationToken ct = default)
        {
            if (Client == null || _settings == null || data == null)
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
            if (Declared) { foreach (var guid in guids) await DeleteDeclaredAsync(guid, ct); return; }   // TASK-1183

            try
            {
                await ExecuteWithRetryAsync(async () =>
                {
                    var deleteApi = Client.GetDeleteApi();
                    foreach (var guid in guids)
                    {
                        var predicate = $"_measurement=\"{MeasurementName}\" AND Guid=\"{guid}\"";
                        await deleteApi.Delete(
                            DateTime.UnixEpoch,
                            DateTime.UtcNow.AddYears(1),
                            predicate,
                            _settings.Bucket,
                            _settings.Organization,
                            ct);
                    }
                }, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)   // TASK-720: a cancellation stays one
            {
                throw new InvalidOperationException($"Failed to bulk delete from InfluxDB", ex);
            }
        }

        #endregion

        #region Retry

        /// <summary>
        /// Executes an async action with retry logic for transient InfluxDB failures.
        /// </summary>
        /// <remarks>
        /// TASK-914: the client's timeout leaves here as a <see cref="TimeoutException"/> (<see cref="Settings.AsTimeout"/>),
        /// transient, so a policy retries it; the caller's cancellation stays one. A retried write is safe: the point is built
        /// once, so it is re-sent with the same series and timestamp and overwrites itself; a delete is idempotent.
        /// </remarks>
        protected async Task ExecuteWithRetryAsync(Func<Task> action, CancellationToken ct = default)
            => await ExecuteWithRetryAsync<bool>(async () => { await action().ConfigureAwait(false); return true; }, ct).ConfigureAwait(false);

        private async Task<TResult> TimedAsync<TResult>(Func<Task<TResult>> action, CancellationToken ct)
        {
            try
            {
                return await action().ConfigureAwait(false);
            }
            catch (Exception ex) when (_settings?.AsTimeout(ex, ct) is { } timeout)
            {
                throw timeout;
            }
        }

        /// <summary>
        /// Executes an async function with retry logic for transient InfluxDB failures.
        /// </summary>
        protected async Task<TResult> ExecuteWithRetryAsync<TResult>(Func<Task<TResult>> action, CancellationToken ct = default)
        {
            if (_settings == null || _settings.RetryPolicy.MaxRetries <= 0)
            {
                return await TimedAsync(action, ct).ConfigureAwait(false);
            }

            var policy = _settings.RetryPolicy;
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    return await TimedAsync(action, ct).ConfigureAwait(false);
                }
                catch (Exception ex) when (attempt < policy.MaxRetries && _settings.IsTransientException(ex))
                {
                    await Task.Delay(policy.GetDelay(attempt + 1), ct).ConfigureAwait(false);
                }
            }
        }

        #endregion

        #region Helper Methods

        // TASK-1183: the opt-in layout's update and delete. Its id is a field, and a Flux delete predicate names only tags and
        // time, so the stored point is found by id first, then replaced or deleted by its key (time and present tags).
        private bool Declared => !InfluxPointLayout.For(typeof(T)).PerEntitySeries;

        private async Task<InfluxPoints.Key?> FindStoredAsync(Guid guid, CancellationToken ct)
        {
            var flux = InfluxReadPlan.ReadById<T>(_settings!.Bucket, MeasurementName, guid);
            var tables = await ExecuteWithRetryAsync(() => Client!.GetQueryApi().QueryAsync(flux, _settings.Organization, ct), ct);
            var record = tables?.SelectMany(table => table.Records).LastOrDefault();
            return record == null ? null : InfluxPoints.KeyOf<T>(record);
        }

        private async Task RequireOnlyPointAsync(InfluxPoints.Key key, Guid guid, CancellationToken ct)
        {
            if (InfluxPoints.IsExact<T>(key)) return;
            var flux = InfluxPoints.IdsUnderKey(_settings!.Bucket, MeasurementName, key);
            var tables = await ExecuteWithRetryAsync(() => Client!.GetQueryApi().QueryAsync(flux, _settings.Organization, ct), ct);
            InfluxPoints.RequireOnly<T>(key, guid, tables?.SelectMany(t => t.Records).Select(r => r.GetValue()?.ToString()));
        }

        private Task DeletePointAsync(InfluxPoints.Key key, CancellationToken ct)
            => ExecuteWithRetryAsync(() => Client!.GetDeleteApi()
                .Delete(key.Time, key.Time, InfluxPoints.DeletePredicate(MeasurementName, key), _settings!.Bucket, _settings.Organization, ct), ct);

        private Task WriteOneAsync(PointData point, CancellationToken ct)
            => ExecuteWithRetryAsync(() => Client!.GetWriteApiAsync().WritePointAsync(point, _settings!.Bucket, _settings.Organization, ct), ct);

        private async Task ReplacePointAsync(T item, InfluxPoints.Key stored, CancellationToken ct)
        {
            var point = ModelToPoint(item);
            var key = InfluxPoints.KeyOf(item);
            if (key.SameAs(stored)) { await WriteOneAsync(point, ct); return; }
            await RequireOnlyPointAsync(stored, item.Guid!.Value, ct);
            // The old point goes after the new one is written, so a failure leaves the entity twice, never lost; unless the old
            // key's delete would remove the new point too, which is only the case when the time and every old tag are kept.
            if (stored.Covers(key)) { await DeletePointAsync(stored, ct); await WriteOneAsync(point, ct); }
            else { await WriteOneAsync(point, ct); await DeletePointAsync(stored, ct); }
        }

        private async Task DeleteDeclaredAsync(Guid guid, CancellationToken ct)
        {
            var stored = await FindStoredAsync(guid, ct);
            if (stored == null) return;   // a key that is not stored is a no-op, as on every backend
            await RequireOnlyPointAsync(stored, guid, ct);
            await DeletePointAsync(stored, ct);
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
        /// Executes an aggregation query over the rows a read returns, with <see cref="Data.Stores.AggregateHelper"/>: the
        /// in-memory aggregation every provider answers as.
        /// </summary>
        /// <remarks>
        /// TASK-906: a query with one aggregate and no filter used to be sent as a native Flux query, which answered
        /// otherwise than the in-memory aggregation in 24 of 27 cases measured (InfluxDB 2): a row per stored point where C#
        /// has one (a series per <c>Guid</c> tag was never regrouped), a Count of field points, a group-by member (a field,
        /// not a tag) not grouped at all, a time bucket of the write time instead of <see cref="Data.Stores.AggregateQuery{T}.TimeColumn"/>,
        /// no row over nothing, a decimal summed as double, and an interval it could not parse read as one hour. It is gone,
        /// with its interval formatter (rule 53); every query takes the path the sync store and a filtered query took.
        /// </remarks>
        public async Task<IReadOnlyList<Data.Stores.AggregateResult>> AggregateAsync(
            Data.Stores.AggregateQuery<T> query,
            CancellationToken ct = default)
        {
            await EnsureInitializedAsync(ct);   // TASK-1003: the TASK-812 gate, as every read; this answered an empty list on an unconfigured store.

            // TASK-1188: the opt-in layout's queries proven exact run as Flux; every other query aggregates in memory.
            var plan = InfluxNativeAggregate.Plan(_settings!.Bucket, MeasurementName, query);
            if (plan != null)
            {
                var answers = new List<(InfluxNativeAggregate.Step, IReadOnlyList<global::InfluxDB.Client.Core.Flux.Domain.FluxRecord>)>();
                foreach (var step in plan)
                {
                    var tables = await ExecuteWithRetryAsync(() => Client!.GetQueryApi().QueryAsync(step.Flux, _settings.Organization, ct), ct);
                    answers.Add((step, tables.SelectMany(table => table.Records).ToList()));
                }
                return InfluxNativeAggregate.Assemble(query, answers);
            }

            var data = await ReadAsync(query.Filter, null, null, null, ct);
            return await Data.Stores.AggregateHelper.LinqAggregateAsync(data, query, ct);
        }

        #endregion
    }
}
