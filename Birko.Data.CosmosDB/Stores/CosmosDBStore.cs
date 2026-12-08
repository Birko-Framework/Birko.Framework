using Birko.Data.CosmosDB.Aggregation;
using Birko.Data.Models;
using Birko.Data.Stores;
using ISettings = Birko.Configuration.ISettings;
using Microsoft.Azure.Cosmos;
using Microsoft.Azure.Cosmos.Linq;
using System;
using Birko.Data.Exceptions;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Net;

namespace Birko.Data.CosmosDB.Stores;

/// <summary>
/// Azure Cosmos DB implementation of IBulkStore for document-based storage with bulk operations.
/// Uses the Microsoft.Azure.Cosmos SDK v3 with the NoSQL API.
/// </summary>
public class CosmosDBStore<T>
    : AbstractBulkStore<T>
    , ISettingsStore<Settings>, ISettingsStore<Birko.Configuration.ISettings>
    , IAggregatableStore<T>
    where T : AbstractModel
{
    private CosmosClient? _cosmosClient;
    private Database? _database;
    private Container? _container;
    private string? _databaseName;
    private string? _containerName;
    protected Settings? _settings;

    /// <summary>
    /// Gets the underlying Cosmos DB client.
    /// </summary>
    public CosmosClient? Client => _cosmosClient;

    /// <summary>
    /// Gets the underlying Cosmos DB container.
    /// </summary>
    public Container? Container => _container;

    /// <summary>
    /// Initializes a new instance of the CosmosDBStore class.
    /// </summary>
    public CosmosDBStore()
    {
    }

    /// <summary>
    /// Initializes a new instance with a connection string.
    /// </summary>
    /// <param name="connectionString">The Cosmos DB connection string.</param>
    /// <param name="databaseName">The database name.</param>
    /// <param name="containerName">The container name. Defaults to the type name.</param>
    /// <param name="settings">
    /// Optional settings supplying the client options — chiefly <c>ConnectionMode</c>, which cannot be
    /// expressed in a Cosmos connection string and defaults to Direct. Pass a Settings with
    /// <c>ConnectionMode = Gateway</c> to reach an account through a proxy/firewall, or the emulator
    /// (TASK-223). Omit for the previous behaviour.
    /// </param>
    public CosmosDBStore(string connectionString, string databaseName, string? containerName = null, Settings? settings = null)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException("Connection string cannot be empty", nameof(connectionString));
        }
        if (string.IsNullOrWhiteSpace(databaseName))
        {
            throw new ArgumentException("Database name cannot be empty", nameof(databaseName));
        }

        _settings = settings ?? new Settings();
        _settings.RequireAddressablePartitionKeyPath();
        _databaseName = databaseName;
        _containerName = containerName ?? Birko.Data.Models.StorageName.Of(typeof(T));   // TASK-1024

        _cosmosClient = new CosmosClient(connectionString, _settings.GetCosmosClientOptions());
    }

    /// <summary>
    /// Initializes a new instance with an existing Cosmos DB container.
    /// </summary>
    /// <param name="container">The Cosmos DB container.</param>
    public CosmosDBStore(Container container)
    {
        _container = container ?? throw new ArgumentNullException(nameof(container));
    }

    #region Settings and Initialization

    /// <summary>
    /// Sets the connection settings.
    /// </summary>
    /// <param name="settings">The CosmosDB settings to use.</param>
    public virtual void SetSettings(Settings settings)
    {
        SetSettings((ISettings)settings);
    }

    /// <summary>
    /// Sets the connection settings via the ISettings interface.
    /// Settings.Location = connection string or endpoint URL,
    /// Settings.Name = database name,
    /// Settings.Password = account key (if using endpoint URL),
    /// Settings.UserName = container name (optional, defaults to type name).
    /// </summary>
    /// <param name="settings">The settings to use.</param>
    public virtual void SetSettings(ISettings settings)
    {
        if (settings is Settings cosmosSettings)
        {
            _settings = cosmosSettings;
        }
        else if (settings is Birko.Configuration.RemoteSettings remote)
        {
            _settings = new Settings();
            _settings.LoadFrom(remote);
        }
        else
        {
            return;
        }

        _settings.RequireAddressablePartitionKeyPath();
        _databaseName = _settings.Name;
        _containerName = !string.IsNullOrWhiteSpace(_settings.UserName) ? _settings.UserName : Birko.Data.Models.StorageName.Of(typeof(T));   // TASK-1024

        if (!string.IsNullOrWhiteSpace(_settings.Password))
        {
            _cosmosClient = new CosmosClient(_settings.Location, _settings.Password, _settings.GetCosmosClientOptions());
        }
        else
        {
            _cosmosClient = new CosmosClient(_settings.Location, _settings.GetCosmosClientOptions());
        }
    }

    /// <inheritdoc />
    protected override void InitCore()
    {
        // TASK-812: every public operation passes through Init first, so a store that was never configured refuses here (reads too: an empty answer from a store that cannot look is a false one), as the SQL stores do (TASK-170).
        if (_container == null && _cosmosClient == null)
            throw new InvalidOperationException(
                $"{GetType().Name} has no Cosmos DB client: call SetSettings with the store's settings first.");
        EnsureDatabaseAndContainerExist();
    }

    /// <inheritdoc />
    protected override void DestroyCore()
    {
        if (_container != null)
        {
            _container.DeleteContainerAsync().GetAwaiter().GetResult();
            _container = null;
        }
    }

    #endregion

    #region Core CRUD Operations - Single Item

    /// <inheritdoc />

    /// <summary>
    /// TASK-625: a create refused because the id is taken is a 409 Conflict, single or from the bulk create's parallel
    /// writes (which may arrive wrapped in an AggregateException). The other items of a bulk create may already be stored.
    /// </summary>
    protected override bool IsDuplicateKeyException(Exception ex)
    {
        if (ex is AggregateException agg) return agg.Flatten().InnerExceptions.Any(IsDuplicateKeyException);
        for (var e = ex; e != null; e = e.InnerException)
        {
            if (e is CosmosException c && c.StatusCode == HttpStatusCode.Conflict) return true;
        }
        return false;
    }

    protected override Guid CreateCore(T data, StoreDataDelegate<T>? storeDelegate = null)
    {
        if (_container == null || data == null) return Guid.Empty;

        data.EnsureGuid();
        data = StoreDelegates.Apply(storeDelegate, data);

        _container.CreateItemAsync(data, new PartitionKey(data.Guid.Value.ToString()))
            .GetAwaiter().GetResult();

        return data.Guid.Value;
    }

    /// <inheritdoc />
    public override T? Read(Guid guid)
    {
        // Overrides the public wrapper to keep Cosmos's point-read, so it must run the lazy-init
        // gate itself (CR-H043: a connectionString-constructed store queried before InitCore had
        // _container == null and returned null instead of auto-initializing).
        EnsureInitialized();
        if (_container == null || guid == Guid.Empty) return null;

        try
        {
            var response = _container.ReadItemAsync<T>(guid.ToString(), new PartitionKey(guid.ToString()))
                .GetAwaiter().GetResult();
            return response.Resource;
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public override IEnumerable<T> Read()
    {
        EnsureInitialized(); // parameterless Read() also bypassed lazy-init (CR-H043)
        if (_container == null) return Enumerable.Empty<T>();

        var query = _container.GetItemLinqQueryable<T>(allowSynchronousQueryExecution: true);
        return query.ToList();
    }

    /// <inheritdoc />
    protected override T? ReadCore(Expression<Func<T, bool>>? filter = null)
    {
        // TASK-220: on .NET 9+ an array's `set.Contains(x.Col)` binds to MemoryExtensions.Contains,
        // which the Cosmos LINQ provider does not know — NotSupportedException("Specified method is
        // not supported"), naming no method, while the List<T> spelling renders IN (1, 5). Rewrite it
        // where the caller's expression arrives, so every use below sees one shape. Same defect and
        // same fix as MongoDB (TASK-218); measured separately rather than assumed.
        filter = CosmosFilterRewrite.Prepare(filter);   // TASK-220, 224, 867, 896: one pre-pass, shared with the view store
        if (_container == null) return null;

        // TASK-834: with no order, "the first match" is any match, so the chunks are asked in turn.
        var chunks = PlanInList(filter, "read", sortedOrPaged: false);
        if (chunks == null) return ReadFirstOne(filter);
        foreach (var chunk in chunks)
        {
            var found = ReadFirstOne(chunk);
            if (found != null) return found;
        }
        return null;
    }

    private T? ReadFirstOne(Expression<Func<T, bool>>? filter)
    {
        var queryable = _container!.GetItemLinqQueryable<T>(allowSynchronousQueryExecution: true);

        if (filter != null)
        {
            return queryable.Where(filter).AsEnumerable().FirstOrDefault();
        }

        return queryable.AsEnumerable().FirstOrDefault();
    }

    #region IN-list chunking (TASK-834)

    /// <inheritdoc cref="AsyncCosmosDBStore{T}.InListChunkSize"/>
    protected virtual int InListChunkSize => CosmosInListChunking.DefaultChunkSize;

    /// <inheritdoc cref="AsyncCosmosDBStore{T}.MaxQueryTextLength"/>
    protected virtual int MaxQueryTextLength => CosmosInListChunking.DefaultMaxQueryTextLength;

    private IReadOnlyList<Expression<Func<T, bool>>>? PlanInList(
        Expression<Func<T, bool>>? filter, string operation, bool sortedOrPaged,
        OrderBy<T>? orderBy = null, int? limit = null, int? offset = null)
        => CosmosInListChunking.Plan(filter, operation, InListChunkSize, MaxQueryTextLength, sortedOrPaged,
            f => BuildQuery(f, orderBy, limit, offset).ToQueryDefinition().QueryText.Length);

    private IReadOnlyList<Expression<Func<T, bool>>>? PlanInListForWrite(Expression<Func<T, bool>> filter, string operation)
    {
        EnsureInitialized();
        if (_container == null) return null;
        filter = CosmosFilterRewrite.Prepare(filter)!;   // TASK-220, 224, 867, 896: one pre-pass, shared with the view store
        return PlanInList(filter, operation, sortedOrPaged: false);
    }

    /// <inheritdoc />
    /// <remarks>
    /// TASK-834: an IN list longer than <see cref="InListChunkSize"/> is updated chunk by chunk. A failure after the
    /// first chunk is a <see cref="CosmosChunkedWriteException"/> naming the chunks applied; nothing is rolled back.
    /// </remarks>
    public override void Update(Expression<Func<T, bool>> filter, Action<T> updateAction)
    {
        RequireFilter(filter, "update", "UpdateAll(updateAction)");
        RequireBoundedFilter(filter, "update", "UpdateAll(updateAction)");
        var chunks = PlanInListForWrite(filter, "update");
        if (chunks == null)
        {
            base.Update(filter, updateAction);
            return;
        }
        CosmosInListChunking.RunWrites(chunks, "update", chunk => base.Update(chunk, updateAction));
    }

    /// <inheritdoc />
    /// <remarks>TASK-834: chunked as <see cref="Update(Expression{Func{T, bool}}, Action{T})"/> is.</remarks>
    public override void Delete(Expression<Func<T, bool>> filter)
    {
        RequireFilter(filter, "delete");
        RequireBoundedFilter(filter, "delete");
        var chunks = PlanInListForWrite(filter, "delete");
        if (chunks == null)
        {
            base.Delete(filter);
            return;
        }
        CosmosInListChunking.RunWrites(chunks, "delete", chunk => base.Delete(chunk));
    }

    #endregion

    /// <inheritdoc />
    protected override void UpdateCore(T data, StoreDataDelegate<T>? storeDelegate = null)
    {
        if (_container == null || data == null) return;
        if (data.Guid == null || data.Guid == Guid.Empty)
        {
            throw new EntityNotFoundException(typeof(T), data.Guid);
        }

        data = StoreDelegates.Apply(storeDelegate, data);

        try
        {
            _container.ReplaceItemAsync(data, data.Guid.Value.ToString(), new PartitionKey(data.Guid.Value.ToString()))
                .GetAwaiter().GetResult();
        }
        catch (CosmosException ex) when (IsItemNotFound(ex))
        {
            throw new EntityNotFoundException(typeof(T), data.Guid);
        }
    }

    /// <summary>
    /// SH-M306 (TASK-555): a replace of an item that is not stored answers 404. Sub-status 1003 is the CONTAINER
    /// missing — an infrastructure failure, not a miss — so it keeps propagating as the CosmosException it is.
    /// </summary>
    private static bool IsItemNotFound(CosmosException ex)
        => ex.StatusCode == HttpStatusCode.NotFound && ex.SubStatusCode != 1003;

    /// <inheritdoc />
    protected override void DeleteCore(T data)
    {
        if (_container == null || data == null || data.Guid == null || data.Guid == Guid.Empty) return;

        DeleteIfStoredAsync(data.Guid.Value).GetAwaiter().GetResult();
    }

    /// <summary>
    /// TASK-719: deleting a key that is not stored is a no-op, as on every other provider; the raw 404
    /// <see cref="CosmosException"/> reached the caller (measured). A missing container (1003) still propagates.
    /// </summary>
    private async System.Threading.Tasks.Task DeleteIfStoredAsync(Guid guid)
    {
        try
        {
            await _container!.DeleteItemAsync<T>(guid.ToString(), new PartitionKey(guid.ToString())).ConfigureAwait(false);
        }
        catch (CosmosException ex) when (IsItemNotFound(ex))
        {
        }
    }

    #endregion

    #region Query and Count Operations

    /// <inheritdoc />
    protected override long CountCore(Expression<Func<T, bool>>? filter = null)
    {
        filter = CosmosFilterRewrite.Prepare(filter);   // TASK-220, 224, 867, 896: one pre-pass, shared with the view store
        if (_container == null) return 0;

        // TASK-834: the chunks' values are distinct, so their counts are disjoint and add up.
        var chunks = PlanInList(filter, "count", sortedOrPaged: false);
        if (chunks == null) return CountOne(filter);
        return chunks.Sum(CountOne);
    }

    private long CountOne(Expression<Func<T, bool>>? filter)
    {
        var queryable = _container!.GetItemLinqQueryable<T>(allowSynchronousQueryExecution: true);

        if (filter != null)
        {
            return queryable.Count(filter);
        }

        return queryable.Count();
    }

    #endregion

    #region Core CRUD Operations - Bulk

    /// <inheritdoc />
    protected override IEnumerable<T> ReadCore(Expression<Func<T, bool>>? filter = null, OrderBy<T>? orderBy = null, int? limit = null, int? offset = null)
    {
        filter = CosmosFilterRewrite.Prepare(filter);   // TASK-220, 224, 867, 896: one pre-pass, shared with the view store
        if (_container == null) return Enumerable.Empty<T>();

        // TASK-834: a long IN list is read chunk by chunk, the results concatenated (the chunks are disjoint). A sort,
        // limit or offset cannot be reproduced over chunks, so such a read stays one query, refused past the ceiling.
        var sortedOrPaged = orderBy?.Fields.Count > 0 || limit.HasValue || offset.HasValue;
        var dateTimeOrder = CosmosDateTimeOrder.Plan(orderBy, typeof(T).Name);   // TASK-902
        var chunks = PlanInList(filter, "read", sortedOrPaged, orderBy, limit, offset);
        if (chunks == null && dateTimeOrder != null)
        {
            return CosmosDateTimeOrder.ReadAsync(filter, dateTimeOrder, limit, offset,
                (f, l, o) => new System.Threading.Tasks.ValueTask<List<T>>(BuildQuery(f, orderBy, l, o).ToList())).GetAwaiter().GetResult();
        }
        if (chunks == null) return BuildQuery(filter, orderBy, limit, offset).ToList();
        return chunks.SelectMany(chunk => BuildQuery(chunk, null, null, null).ToList()).ToList();
    }

    private IQueryable<T> BuildQuery(Expression<Func<T, bool>>? filter, OrderBy<T>? orderBy, int? limit, int? offset)
    {
        IQueryable<T> query = _container!.GetItemLinqQueryable<T>(allowSynchronousQueryExecution: true);

        if (filter != null)
        {
            query = query.Where(filter);
        }

        if (orderBy?.Fields.Count > 0)
        {
            for (int i = 0; i < orderBy.Fields.Count; i++)
            {
                var field = orderBy.Fields[i];
                var param = Expression.Parameter(typeof(T), "x");
                var property = Expression.Property(param, field.PropertyName);
                var lambda = Expression.Lambda(property, param);

                var methodName = i == 0
                    ? (field.Descending ? "OrderByDescending" : "OrderBy")
                    : (field.Descending ? "ThenByDescending" : "ThenBy");

                var method = typeof(Queryable).GetMethods()
                    .First(m => m.Name == methodName && m.GetParameters().Length == 2)
                    .MakeGenericMethod(typeof(T), property.Type);

                query = (IQueryable<T>)method.Invoke(null, new object[] { query, lambda })!;
            }
        }

        if (offset.HasValue)
        {
            query = query.Skip(offset.Value);
        }

        if (limit.HasValue)
        {
            query = query.Take(limit.Value);
        }

        return query;
    }

    /// <inheritdoc />
    protected override void CreateCore(IEnumerable<T> data, StoreDataDelegate<T>? storeDelegate = null)
    {
        if (_container == null || data == null) return;

        var tasks = new List<System.Threading.Tasks.Task>();

        foreach (var itemSource in data)
        {
            var item = itemSource;
            if (item == null) continue;

            item.EnsureGuid();
            item = StoreDelegates.Apply(storeDelegate, item);

            tasks.Add(_container.CreateItemAsync(item, new PartitionKey(item.Guid.Value.ToString())));
        }

        System.Threading.Tasks.Task.WhenAll(tasks).GetAwaiter().GetResult();
    }

    /// <inheritdoc />
    protected override void UpdateCore(IEnumerable<T> data, StoreDataDelegate<T>? storeDelegate = null)
    {
        if (_container == null || data == null) return;

        // TASK-555: each replace reports its own miss — Task.WhenAll surfaced only the first failure — and the stored
        // items are still written. Any other failure propagates as before.
        var missing = new System.Collections.Concurrent.ConcurrentBag<Guid>();
        var tasks = new List<System.Threading.Tasks.Task>();

        foreach (var itemSource in data)
        {
            var item = itemSource;
            if (item == null) continue;
            if (item.Guid == null || item.Guid == Guid.Empty)
            {
                missing.Add(Guid.Empty);
                continue;
            }

            item = StoreDelegates.Apply(storeDelegate, item);
            tasks.Add(ReplaceOrRecordMissAsync(item, missing));
        }

        System.Threading.Tasks.Task.WhenAll(tasks).GetAwaiter().GetResult();
        EntityNotFoundException.ThrowIfAny(typeof(T), missing);
    }

    private async System.Threading.Tasks.Task ReplaceOrRecordMissAsync(T item, System.Collections.Concurrent.ConcurrentBag<Guid> missing)
    {
        try
        {
            await _container!.ReplaceItemAsync(item, item.Guid!.Value.ToString(), new PartitionKey(item.Guid.Value.ToString())).ConfigureAwait(false);
        }
        catch (CosmosException ex) when (IsItemNotFound(ex))
        {
            missing.Add(item.Guid!.Value);
        }
    }

    /// <inheritdoc />
    protected override void DeleteCore(IEnumerable<T> data)
    {
        if (_container == null || data == null) return;

        var tasks = new List<System.Threading.Tasks.Task>();

        foreach (var item in data)
        {
            if (item == null || item.Guid == null || item.Guid == Guid.Empty) continue;

            tasks.Add(DeleteIfStoredAsync(item.Guid.Value));   // TASK-719
        }

        System.Threading.Tasks.Task.WhenAll(tasks).GetAwaiter().GetResult();
    }

    #endregion

    #region Database Utilities

    /// <summary>
    /// Ensures the database and container exist, creating them if needed.
    /// </summary>
    public void EnsureDatabaseAndContainerExist()
    {
        if (_cosmosClient == null || string.IsNullOrEmpty(_databaseName)) return;

        _database = _cosmosClient.CreateDatabaseIfNotExistsAsync(_databaseName)
            .GetAwaiter().GetResult().Database;

        _container = _database.CreateContainerIfNotExistsAsync(
            _containerName ?? Birko.Data.Models.StorageName.Of(typeof(T)),
            _settings?.EffectivePartitionKeyPath ?? "/id"
        ).GetAwaiter().GetResult().Container;
    }

    /// <summary>
    /// Checks if the Cosmos DB endpoint is reachable.
    /// </summary>
    /// <returns>True if the endpoint is reachable, false otherwise.</returns>
    public bool IsHealthy()
    {
        if (_cosmosClient == null) return false;

        try
        {
            _cosmosClient.ReadAccountAsync().GetAwaiter().GetResult();
            return true;
        }
        catch
        {
            return false;
        }
    }

    #endregion

    #region Aggregation

    /// <summary>
    /// Executes a synchronous aggregation query using native Cosmos DB SQL aggregation.
    /// Builds a GROUP BY query with aggregate functions (SUM, AVG, MIN, MAX, COUNT).
    /// </summary>
    /// <remarks>
    /// TASK-876: <c>query.Filter</c> is rendered as the store's own reads render it (<see cref="BuildAggregateQuery"/>);
    /// it used to be dropped. The store initialises first, as every read does: before, an aggregate on a fresh store
    /// answered nothing.
    /// </remarks>
    public IReadOnlyList<AggregateResult> Aggregate(AggregateQuery<T> query)
    {
        if (query == null) throw new ArgumentNullException(nameof(query));
        query.ThrowIfStringOrderNotOrdinal($"Cosmos DB aggregate of {typeof(T).Name}");   // TASK-907: before any data
        EnsureInitialized();
        if (_container == null) return Array.Empty<AggregateResult>();

        var plan = BuildAggregateQuery(query);

        var results = new List<AggregateResult>();
        using var iterator = _container.GetItemQueryIterator<System.Text.Json.JsonElement>(plan.Query);
        while (iterator.HasMoreResults)
        {
            var response = iterator.ReadNextAsync().GetAwaiter().GetResult();
            foreach (var doc in response)
            {
                results.Add(plan.Read(doc));
            }
        }

        results = AggregateHelper.ApplyOrderingAndPaging(results, query.OrderBy, query.Offset, query.Limit, query.StringComparison);

        return results.AsReadOnly();
    }

    /// <summary>
    /// TASK-876: the aggregation query, its WHERE rendered exactly as a read renders the filter: the same rewrites, then
    /// <see cref="BuildQuery"/>'s <c>Where</c>. Groups cannot be merged across IN-list chunks, so a list past the ceiling
    /// is refused by name before any request, as a sorted read's is. TASK-885: the plan also reads each answered row
    /// (nullable SUM, time bucket), and refuses a time bucket it cannot answer before any request.
    /// </summary>
    private CosmosAggregatePlan BuildAggregateQuery(AggregateQuery<T> query)
    {
        var filter = CosmosFilterRewrite.Prepare(query.Filter);   // TASK-220, 224, 867, 896: one pre-pass, shared with the view store

        CosmosAggregatePlan Render(Expression<Func<T, bool>>? f)
            => CosmosAggregationHelper.BuildAggregateQuery(query, f == null ? null : BuildQuery(f, null, null, null).ToQueryDefinition());

        CosmosInListChunking.Plan(filter, "aggregate", InListChunkSize, MaxQueryTextLength, sortedOrPaged: true,
            f => Render(f).Query.QueryText.Length, "groups and aggregates cannot be combined across chunks");
        return Render(filter);
    }

    #endregion
}
