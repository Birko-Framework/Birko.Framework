using InfluxDB.Client.Api.Domain;
using InfluxDB.Client.Writes;
using System;
using Birko.Data.Stores;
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
            // TASK-1180: an invalid layout declaration is refused here, and the opt-in layout is refused until EPIC-026 builds
            // it, so a declared model is never written or read in the old layout as if the declaration were honoured (rule 55).
            if (!InfluxPointLayout.For(typeof(T)).PerEntitySeries)
                throw new NotSupportedException(
                    $"{typeof(T).Name} declares the opt-in InfluxDB layout ([InfluxTimestamp]), which this store does not write or read yet (EPIC-026).");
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

            var flux = $"from(bucket: \"{_settings.Bucket}\") " +
                       $"|> range(start: 0) " +
                       $"|> filter(fn: (r) => r._measurement == \"{MeasurementName}\") " +
                       $"|> filter(fn: (r) => r.Guid == \"{guid}\") " +
                       $"|> pivot(rowKey: [\"_time\"], columnKey: [\"_field\"], valueColumn: \"_value\") " +
                       $"|> last()";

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

            var flux = $"from(bucket: \"{_settings.Bucket}\") " +
                       $"|> range(start: 0) " +
                       $"|> filter(fn: (r) => r._measurement == \"{MeasurementName}\") " +
                       $"|> pivot(rowKey: [\"_time\"], columnKey: [\"_field\"], valueColumn: \"_value\") " +
                       $"|> last()";

            try
            {
                return ExecuteWithRetry(() =>
                {
                    var queryApi = Client.GetQueryApi();
                    var records = queryApi.QueryAsync(flux, _settings.Organization).GetAwaiter().GetResult();
                    if (records != null && records.Count > 0 && records[0].Records.Count > 0)
                    {
                        var items = records[0].Records.Select(r => MapRecordToModel(r)).Where(x => x != null)!;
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

            var flux = $"from(bucket: \"{_settings.Bucket}\") " +
                       $"|> range(start: 0) " +
                       $"|> filter(fn: (r) => r._measurement == \"{MeasurementName}\") " +
                       $"|> pivot(rowKey: [\"_time\"], columnKey: [\"_field\"], valueColumn: \"_value\") " +
                       $"|> group() " +
                       $"|> distinct(column: \"Guid\") " +
                       $"|> count()";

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
        /// </remarks>
        protected override void UpdateCore(T data, Data.Stores.StoreDataDelegate<T>? storeDelegate = null)
        {
            if (Client == null || _settings == null || data == null || data.Guid == null || data.Guid == Guid.Empty) return;

            data = StoreDelegates.Apply(storeDelegate, data);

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

        /// <summary>
        /// Converts a model to an InfluxDB point.
        /// </summary>
        /// <param name="model">The model to convert.</param>
        /// <returns>An InfluxDB point data.</returns>
        protected virtual PointData ModelToPoint(T model)
        {
            var point = PointData.Measurement(MeasurementName)
                .Tag("Guid", model.Guid?.ToString() ?? string.Empty)
                .Timestamp(DateTime.UtcNow, WritePrecision.Ns);

            var properties = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.Name != "Guid" && p.CanRead);

            foreach (var prop in properties)
            {
                var value = prop.GetValue(model);
                if (value == null)
                {
                    continue;
                }

                var propType = Nullable.GetUnderlyingType(prop.PropertyType) ?? prop.PropertyType;

                if (propType == typeof(string))
                {
                    point = point.Field(prop.Name, (string)value);
                }
                else if (propType == typeof(int))
                {
                    point = point.Field(prop.Name, (int)value);
                }
                else if (propType == typeof(long))
                {
                    point = point.Field(prop.Name, (long)value);
                }
                else if (propType == typeof(float))
                {
                    point = point.Field(prop.Name, (float)value);
                }
                else if (propType == typeof(double))
                {
                    point = point.Field(prop.Name, (double)value);
                }
                else if (propType == typeof(decimal))
                {
                    point = point.Field(prop.Name, (double)(decimal)value);
                }
                else if (propType == typeof(bool))
                {
                    point = point.Field(prop.Name, (bool)value);
                }
                else if (propType == typeof(DateTime))
                {
                    point = point.Field(prop.Name, ((DateTime)value).ToString("o"));
                }
                else if (propType == typeof(Guid))
                {
                    point = point.Field(prop.Name, value.ToString());
                }
                else
                {
                    point = point.Field(prop.Name, value.ToString());
                }
            }

            return point;
        }

        /// <summary>
        /// Maps an InfluxDB FluxRecord back to a model instance.
        /// </summary>
        /// <param name="record">The flux record to map.</param>
        /// <returns>The mapped model instance, or null if mapping fails.</returns>
        protected virtual T? MapRecordToModel(global::InfluxDB.Client.Core.Flux.Domain.FluxRecord record)
        {
            try
            {
                var model = Activator.CreateInstance<T>();
                var values = record.Values;

                // Set Guid from tag
                if (values.ContainsKey("Guid"))
                {
                    var guidStr = values["Guid"]?.ToString();
                    if (!string.IsNullOrEmpty(guidStr) && Guid.TryParse(guidStr, out var guid))
                    {
                        model.Guid = guid;
                    }
                }

                var properties = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                    .Where(p => p.Name != "Guid" && p.CanWrite);

                foreach (var prop in properties)
                {
                    if (!values.ContainsKey(prop.Name))
                    {
                        continue;
                    }

                    var value = values[prop.Name];
                    if (value == null)
                    {
                        continue;
                    }

                    try
                    {
                        var propType = Nullable.GetUnderlyingType(prop.PropertyType) ?? prop.PropertyType;

                        if (propType == typeof(string))
                        {
                            prop.SetValue(model, value.ToString());
                        }
                        else if (propType == typeof(int))
                        {
                            prop.SetValue(model, Convert.ToInt32(value));
                        }
                        else if (propType == typeof(long))
                        {
                            prop.SetValue(model, Convert.ToInt64(value));
                        }
                        else if (propType == typeof(float))
                        {
                            prop.SetValue(model, Convert.ToSingle(value));
                        }
                        else if (propType == typeof(double))
                        {
                            prop.SetValue(model, Convert.ToDouble(value));
                        }
                        else if (propType == typeof(decimal))
                        {
                            prop.SetValue(model, Convert.ToDecimal(value));
                        }
                        else if (propType == typeof(bool))
                        {
                            prop.SetValue(model, Convert.ToBoolean(value));
                        }
                        else if (propType == typeof(DateTime))
                        {
                            if (value is string dateStr)
                            {
                                prop.SetValue(model, InfluxReadPlan.ParseDateTime(dateStr));   // TASK-720
                            }
                            else
                            {
                                prop.SetValue(model, Convert.ToDateTime(value));
                            }
                        }
                        else if (propType == typeof(Guid))
                        {
                            if (Guid.TryParse(value.ToString(), out var guidValue))
                            {
                                prop.SetValue(model, guidValue);
                            }
                        }
                        else
                        {
                            prop.SetValue(model, Convert.ChangeType(value, propType));
                        }
                    }
                    catch
                    {
                        // Skip properties that fail to convert
                    }
                }

                return model;
            }
            catch (Exception ex)
            {
                // CR-L122: the per-property inner catch above still skips an individual field that fails to
                // convert, but a structural failure (constructor/reflection) is surfaced instead of silently
                // returning null — otherwise, combined with the bulk read's Where(model != null), corrupt or
                // schema-mismatched rows vanished with no signal and masked real round-trip bugs.
                throw new InvalidOperationException(
                    $"Failed to map InfluxDB record to {typeof(T).Name}.", ex);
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

            var data = Read(query.Filter, null, null, null);
            return Data.Stores.AggregateHelper.LinqAggregate(data, query);
        }

        #endregion
    }
}
