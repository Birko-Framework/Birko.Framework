using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Birko.Data.Stores;
using Birko.Data.Views;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace Birko.Data.MongoDB.Views;

/// <summary>
/// MongoDB implementation of <see cref="IViewStore{TView}"/>.
/// Executes aggregation pipelines translated from ViewDefinition.
/// </summary>
public class MongoViewStore<TView> : IViewStore<TView> where TView : class, new()
{
    private readonly IMongoDatabase _database;
    private readonly ViewDefinition _definition;
    private readonly List<BsonDocument> _basePipeline;

    public MongoViewStore(IMongoDatabase database, ViewDefinition definition)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _definition = definition ?? throw new ArgumentNullException(nameof(definition));
        _basePipeline = MongoViewTranslator.TranslatePipeline(definition);

        // The rendered $match below and DeserializeView both read TView's class map, so it has to
        // agree with the projection this same definition produces (TASK-219).
        MongoViewSerialization.EnsureRegistered<TView>(definition);
    }

    public MongoViewStore(MongoDBClient client, ViewDefinition definition)
        : this(client?.Database ?? throw new ArgumentNullException(nameof(client)), definition)
    {
    }

    public async Task<IEnumerable<TView>> QueryAsync(
        Expression<Func<TView, bool>>? filter = null,
        OrderBy<TView>? orderBy = null,
        int? limit = null,
        int? offset = null,
        CancellationToken ct = default)
    {
        // TASK-180, SH-L358: a negative limit or offset is refused and a limit of 0 is no rows, as the other view stores
        // answer. $limit is only emitted for a positive limit, so 0 returned every document.
        ViewPaging.Require(limit, offset);
        if (limit == 0) return Array.Empty<TView>();
        var pipeline = BuildQueryStages(filter, orderBy, offset, limit);
        var results = await ExecutePipelineAsync(pipeline, ct).ConfigureAwait(false);
        return results.Select(DeserializeView);
    }

    public async Task<TView?> QueryFirstAsync(
        Expression<Func<TView, bool>>? filter = null,
        CancellationToken ct = default)
    {
        var pipeline = BuildQueryStages(filter, null, null, 1);
        var results = await ExecutePipelineAsync(pipeline, ct).ConfigureAwait(false);
        var first = results.FirstOrDefault();
        return first != null ? DeserializeView(first) : null;
    }

    public async Task<long> CountAsync(
        Expression<Func<TView, bool>>? filter = null,
        CancellationToken ct = default)
    {
        var pipeline = BuildQueryStages(filter, null, null, null);
        pipeline.Add(new BsonDocument("$count", "count"));

        var results = await ExecutePipelineAsync(pipeline, ct).ConfigureAwait(false);
        var countDoc = results.FirstOrDefault();
        return countDoc?.GetValue("count", 0).ToInt64() ?? 0;
    }

    // Query-time stages only ($match/$sort/$skip/$limit over the VIEW's field shape). The base
    // pipeline ($lookup/$group/$project) is prepended ONLY when running on-the-fly against the source
    // collection; the persistent MongoDB view already has the base pipeline applied, so re-adding it
    // would re-run the base over already-projected documents and produce wrong/empty results (CR-C15).
    private List<BsonDocument> BuildQueryStages(
        Expression<Func<TView, bool>>? filter,
        OrderBy<TView>? orderBy,
        int? offset,
        int? limit)
    {
        var pipeline = new List<BsonDocument>();
        // TASK-867: an ordering against null is false in C#; MongoDB's `$gte: null` matches the null rows (measured).
        filter = Birko.Data.MongoDB.Stores.MongoStringComparison.Checked(Birko.Data.Expressions.NullOrderingFold.Rewrite(filter));   // TASK-1159

        // Add $match for filter (operates on view fields — valid both against the persistent view and
        // after the base $project on the on-the-fly path)
        if (filter != null)
        {
            var filterDef = Builders<TView>.Filter.Where(filter);
            var serializer = BsonSerializer.SerializerRegistry.GetSerializer<TView>();
            var renderArgs = new RenderArgs<TView>(serializer, BsonSerializer.SerializerRegistry);
            var rendered = filterDef.Render(renderArgs);
            pipeline.Add(new BsonDocument("$match", rendered));
        }

        // Add $sort
        if (orderBy?.Fields != null && orderBy.Fields.Any())
        {
            var sortDoc = new BsonDocument();
            foreach (var field in orderBy.Fields)
            {
                sortDoc.Add(field.PropertyName, field.Descending ? -1 : 1);
            }
            pipeline.Add(new BsonDocument("$sort", sortDoc));
        }

        // Add $skip and $limit
        if (offset.HasValue && offset.Value > 0)
        {
            pipeline.Add(new BsonDocument("$skip", offset.Value));
        }

        if (limit.HasValue && limit.Value > 0)
        {
            pipeline.Add(new BsonDocument("$limit", limit.Value));
        }

        return pipeline;
    }

    private async Task<List<BsonDocument>> ExecutePipelineAsync(List<BsonDocument> stages, CancellationToken ct)
    {
        var collectionName = MongoViewTranslator.GetCollectionName(_definition.PrimarySource);

        if (_definition.QueryMode == Birko.Data.Views.ViewQueryMode.Persistent ||
            _definition.QueryMode == Birko.Data.Views.ViewQueryMode.Auto)
        {
            var viewName = _definition.Name;
            if (!string.IsNullOrEmpty(viewName))
            {
                // CR-M122: decide explicitly whether to use the persistent view. Aggregating against a
                // non-existent MongoDB view/collection returns an EMPTY cursor rather than throwing, so
                // the old `catch (MongoCommandException) when (Auto)` fallback never fired — Auto mode
                // silently returned empty when the view was missing. For Auto, check existence first and
                // only use the view if it actually exists; for Persistent, use it unconditionally.
                // TASK-151 (SH-M392): Persistent also checks, and a missing view is an error. Aggregating over a view
                // that was never created (or was dropped) answered an empty cursor, indistinguishable from an empty view.
                var exists = await ViewExistsAsync(viewName, ct).ConfigureAwait(false);
                if (!exists && _definition.QueryMode == Birko.Data.Views.ViewQueryMode.Persistent)
                {
                    throw new InvalidOperationException(
                        $"Persistent view '{viewName}' does not exist. Create it with IViewManager.EnsureAsync, or use Auto mode.");
                }
                if (exists)
                {
                    var viewCollection = _database.GetCollection<BsonDocument>(viewName);
                    var viewPipeline = PipelineDefinition<BsonDocument, BsonDocument>.Create(stages);
                    var cursor = await viewCollection.AggregateAsync(viewPipeline, null, ct).ConfigureAwait(false);
                    return await cursor.ToListAsync(ct).ConfigureAwait(false);
                }
                // Auto mode + missing view → fall through to on-the-fly.
            }
        }

        // On-the-fly: run against the primary source collection. The base pipeline
        // ($lookup/$group/$project) must run first to shape the documents into the view, then the
        // query stages ($match/$sort/$skip/$limit) apply on the projected view fields.
        var onTheFlyStages = new List<BsonDocument>(_basePipeline);
        onTheFlyStages.AddRange(stages);

        var collection = _database.GetCollection<BsonDocument>(collectionName);
        var pipeline = PipelineDefinition<BsonDocument, BsonDocument>.Create(onTheFlyStages);
        // TASK-912: compared as C# compares (Collation.Simple). On a source collection with a default collation the pipeline
        // ran in it (measured: "zebra" and "Zebra" one group). A persistent view has the simple collation unless created
        // with another, and refuses a different one per query, so it is queried without one.
        var result = await collection.AggregateAsync(pipeline, new AggregateOptions { Collation = Collation.Simple }, ct).ConfigureAwait(false);
        return await result.ToListAsync(ct).ConfigureAwait(false);
    }

    private async Task<bool> ViewExistsAsync(string viewName, CancellationToken ct)
    {
        // Mirrors MongoViewManager.ExistsAsync: a VIEW of that name (TASK-151: an ordinary collection of the name is not one).
        var filter = new BsonDocument { { "name", viewName }, { "type", "view" } };
        var collections = await _database.ListCollectionNamesAsync(
            new ListCollectionNamesOptions { Filter = filter }, ct).ConfigureAwait(false);
        return await collections.AnyAsync(ct).ConfigureAwait(false);
    }

    private TView DeserializeView(BsonDocument doc)
    {
        // TASK-907: a row whose string Min / Max MongoDB answered in code-point order where Ordinal differs is refused.
        foreach (var aggregate in _definition.Aggregates.Where(MongoViewTranslator.IsStringExtreme))
        {
            Aggregation.StoreAggregationHelper.ThrowIfUnsound(doc, MongoViewTranslator.CheckOwner(aggregate), aggregate.Function,
                $"MongoDB view {_definition.Name ?? typeof(TView).Name}", $"{aggregate.SourceType.Name}.{aggregate.SourceProperty}");
        }
        DropNullsForNonNullableMembers(doc);
        return BsonSerializer.Deserialize<TView>(doc);
    }

    /// <summary>
    /// TASK-1144 (the user's decision): an aggregate with no value (Avg, Min or Max over no documents, TASK-886's one
    /// empty row, or over only nulls) is null in a nullable view property and the type's default in a non-nullable one, as
    /// on every backend. MongoDB answers BSON null, which the driver cannot put into an <c>int</c> or a <c>double</c>
    /// (measured: FormatException), so such an element is removed and the member keeps its default.
    /// </summary>
    private static void DropNullsForNonNullableMembers(BsonDocument doc)
    {
        foreach (var member in BsonClassMap.LookupClassMap(typeof(TView)).AllMemberMaps)
        {
            var type = member.MemberType;
            if (!type.IsValueType || Nullable.GetUnderlyingType(type) != null) continue;
            if (doc.TryGetValue(member.ElementName, out var value) && value.IsBsonNull) doc.Remove(member.ElementName);
        }
    }
}
