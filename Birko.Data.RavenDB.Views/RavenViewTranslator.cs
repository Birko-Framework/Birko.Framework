using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Birko.Data.Stores;
using Birko.Data.Views;
using Raven.Client.Documents.Conventions;

namespace Birko.Data.RavenDB.Views;

/// <summary>
/// Translates a portable <see cref="ViewDefinition"/> into RavenDB index definition strings (Map/Reduce).
/// </summary>
public static class RavenViewTranslator
{
    /// <summary>
    /// Translates a <see cref="ViewDefinition"/> into a RavenDB Map/Reduce pair.
    /// Returns a tuple where <c>map</c> is always populated and <c>reduce</c> is null for non-aggregate views.
    /// </summary>
    public static (string map, string? reduce) TranslateToMapReduce(ViewDefinition definition)
        => TranslateToMapReduce(definition, null);

    /// <summary>
    /// Translates a view to an index map (and reduce), naming collections with <paramref name="collectionName"/>.
    /// </summary>
    /// <param name="collectionName">
    /// The document store's collection naming (<c>store.Conventions.GetCollectionName</c>); null uses Raven's default
    /// convention, the one a store built from <c>Settings</c> uses.
    /// </param>
    /// <remarks>
    /// TASK-151 (SH-M399): the map read <c>docs.{TypeName}</c>, but documents are stored under the convention's
    /// collection name (<c>Order</c> is in <c>Orders</c>), so every view index was over an empty collection.
    /// </remarks>
    public static (string map, string? reduce) TranslateToMapReduce(ViewDefinition definition, Func<Type, string>? collectionName)
    {
        if (definition == null)
        {
            throw new ArgumentNullException(nameof(definition));
        }

        collectionName ??= DocumentConventions.DefaultGetCollectionName;
        var map = BuildMapExpression(definition, collectionName);
        var reduce = definition.HasAggregates ? BuildReduceExpression(definition) : null;

        return (map, reduce);
    }

    private static string Collection(Func<Type, string> collectionName, Type type)
    {
        var name = collectionName(type);
        if (string.IsNullOrEmpty(name) || !(char.IsLetter(name[0]) || name[0] == '_') || !name.All(c => char.IsLetterOrDigit(c) || c == '_'))
        {
            throw new NotSupportedException($"Collection '{name}' of '{type.Name}' is not an identifier an index map can name.");
        }
        return name;
    }

    private static string BuildMapExpression(ViewDefinition definition, Func<Type, string> collectionName)
    {
        var sb = new StringBuilder();
        var primary = Collection(collectionName, definition.PrimarySource);

        if (definition.HasJoins)
        {
            sb.Append($"from entity in docs.{primary}");
            sb.AppendLine();

            // TASK-151 (SH-M398): LoadDocument<Right>(entity.Key) did not compile on the server (it knows no CLR model
            // types, and the string form needs the collection), and it treated the raw key as a document id. A
            // document's id is "{collection}/{guid}" (RavenDocumentId.For), so a join loads by the right model's
            // identity only, builds that id, and an Inner join drops the parents that loaded nothing.
            for (int i = 0; i < definition.Joins.Count; i++)
            {
                var join = definition.Joins[i];
                if (join.RightProperty != nameof(Birko.Data.Models.AbstractModel.Guid))
                {
                    throw new NotSupportedException(
                        $"A RavenDB view joins '{join.RightType.Name}' only on its identity (Guid): an index loads a related document by id, not by '{join.RightProperty}'.");
                }
                if (join.JoinType != JoinType.Inner && join.JoinType != JoinType.LeftOuter)
                {
                    throw new NotSupportedException(
                        $"A {join.JoinType} join of '{join.LeftType.Name}' and '{join.RightType.Name}' cannot be a RavenDB view; use Inner or LeftOuter.");
                }

                var joinAlias = i == 0 ? "joined" : $"joined{i + 1}";
                var leftAlias = GetSourceAlias(join.LeftType, definition);
                var right = Collection(collectionName, join.RightType);
                sb.AppendLine($"let {joinAlias} = LoadDocument(\"{right}/\" + {leftAlias}.{join.LeftProperty}, \"{right}\")");
                if (join.JoinType == JoinType.Inner)
                {
                    sb.AppendLine($"where {joinAlias} != null");
                }
            }

            sb.Append("select new { ");
            sb.Append(BuildSelectFields(definition));
            sb.Append(" }");
        }
        else
        {
            // Simple map without joins
            sb.Append($"from entity in docs.{primary}");
            sb.AppendLine();
            sb.Append("select new { ");
            sb.Append(BuildSelectFields(definition));
            sb.Append(" }");
        }

        return sb.ToString();
    }

    private static string BuildSelectFields(ViewDefinition definition)
    {
        var parts = new List<string>();

        // Add regular fields
        foreach (var field in definition.Fields)
        {
            var sourceAlias = GetSourceAlias(field.SourceType, definition);
            parts.Add($"{field.ViewProperty} = {SourcePath(sourceAlias, field)}");
        }

        // Add aggregate fields for map phase (emit raw values for reduce)
        foreach (var agg in definition.Aggregates)
        {
            var sourceAlias = GetSourceAlias(agg.SourceType, definition);
            switch (agg.Function)
            {
                case AggregateFunction.Count:
                    parts.Add($"{agg.ViewProperty} = 1");
                    break;
                case AggregateFunction.Sum:
                case AggregateFunction.Min:
                case AggregateFunction.Max:
                    // TASK-180, SH-L361: the builder never makes one without a source; skipped, the reduce still read the
                    // field the map did not emit. Refused (rule 53).
                    parts.Add($"{agg.ViewProperty} = {sourceAlias}.{agg.SourceProperty ?? throw MissingSource(agg)}");
                    break;
                case AggregateFunction.Avg:
                    if (agg.SourceProperty != null)
                    {
                        // Re-reduce-safe average (CR-H078): carry a running _Sum alongside the raw
                        // ViewProperty so the reduce can recompute Sum/Count each pass instead of
                        // re-summing already-averaged partials.
                        parts.Add($"{agg.ViewProperty} = {sourceAlias}.{agg.SourceProperty}");
                        parts.Add($"{agg.ViewProperty}_Sum = {sourceAlias}.{agg.SourceProperty}");
                    }
                    break;
            }
        }

        // For Avg, emit a count helper field so reduce can compute the average. TASK-906: it counts the non-null values
        // only, as LINQ's Average does; it counted every row, so the AVG of {3, null} was 1.5 (measured).
        var avgAggregates = definition.Aggregates.Where(a => a.Function == AggregateFunction.Avg && a.SourceProperty != null).ToList();
        foreach (var avg in avgAggregates)
        {
            parts.Add($"{avg.ViewProperty}_Count = ({GetSourceAlias(avg.SourceType, definition)}.{avg.SourceProperty} != null ? 1 : 0)");
        }

        return string.Join(", ", parts);
    }

    /// <summary>
    /// TASK-843: the whole member path, <c>entity.Sub.X</c>; a nested source used to arrive as its last name and read
    /// the document's top-level field (measured on RavenDB 6). A document stores member names as declared. Each object
    /// on the way is null-guarded into an explicit <c>null</c>: reading through a missing object yields an implicit
    /// null, which the index does not store, and the projection then fell back to the document's same-named top-level
    /// field (measured: a null <c>Sub.Deep</c> read the row's <c>Level</c>). One segment renders as it always did.
    /// </summary>
    private static string SourcePath(string sourceAlias, FieldSelector field)
    {
        var path = $"{sourceAlias}.{string.Join(".", field.SourcePath)}";
        if (!field.IsNested)
        {
            return path;
        }

        var guards = new List<string>();
        for (var i = 1; i < field.SourcePath.Count; i++)
        {
            guards.Add($"{sourceAlias}.{string.Join(".", field.SourcePath.Take(i))} == null");
        }
        return $"({string.Join(" || ", guards)} ? null : {path})";
    }

    private static string GetSourceAlias(Type sourceType, ViewDefinition definition)
    {
        if (sourceType == definition.PrimarySource)
        {
            return "entity";
        }

        // Find the join index for this type
        for (int i = 0; i < definition.Joins.Count; i++)
        {
            if (definition.Joins[i].RightType == sourceType)
            {
                return i == 0 ? "joined" : $"joined{i + 1}";
            }
        }

        // Fallback to entity if type is not found in joins
        return "entity";
    }

    private static string BuildReduceExpression(ViewDefinition definition)
    {
        var sb = new StringBuilder();

        // Build group by key
        var groupByFields = new List<string>();
        foreach (var grp in definition.GroupBy)
        {
            // Find the matching view property name for the group-by source property
            var viewProperty = FindViewPropertyForGroupBy(grp, definition);
            groupByFields.Add($"result.{viewProperty}");
        }

        // If no explicit group-by but we have fields, group by all non-aggregate fields
        if (groupByFields.Count == 0)
        {
            foreach (var field in definition.Fields)
            {
                groupByFields.Add($"result.{field.ViewProperty}");
            }
        }

        sb.Append("from result in results");
        sb.AppendLine();

        if (groupByFields.Count == 0)
        {
            // Aggregate-only view with no GroupBy clauses and no regular fields: emit a global
            // aggregate over a constant key rather than the invalid `group result by new {  }` an
            // empty composite would produce (RavenDB would reject it at index-put with an opaque error).
            sb.AppendLine("group result by 1 into g");
        }
        else if (groupByFields.Count == 1)
        {
            sb.AppendLine($"group result by {groupByFields[0]} into g");
        }
        else
        {
            sb.Append("group result by new { ");
            sb.Append(string.Join(", ", groupByFields));
            sb.AppendLine(" } into g");
        }

        sb.Append("select new { ");

        var selectParts = new List<string>();

        // Emit grouped fields from key
        if (groupByFields.Count == 1)
        {
            var fieldName = groupByFields[0].Replace("result.", "");
            selectParts.Add($"{fieldName} = g.Key");
        }
        else
        {
            foreach (var grpField in groupByFields)
            {
                var fieldName = grpField.Replace("result.", "");
                selectParts.Add($"{fieldName} = g.Key.{fieldName}");
            }
        }

        // Emit aggregate fields
        foreach (var agg in definition.Aggregates)
        {
            switch (agg.Function)
            {
                case AggregateFunction.Count:
                    selectParts.Add($"{agg.ViewProperty} = g.Sum(x => x.{agg.ViewProperty})");
                    break;
                case AggregateFunction.Sum:
                    selectParts.Add($"{agg.ViewProperty} = g.Sum(x => x.{agg.ViewProperty})");
                    break;
                case AggregateFunction.Avg:
                    // Re-reduce-safe average (CR-H078): sum the running _Sum and _Count separately
                    // (both stable under RavenDB's incremental re-reduce) and recompute the ratio
                    // each pass. Summing the already-averaged ViewProperty would double-average.
                    selectParts.Add($"{agg.ViewProperty}_Sum = g.Sum(x => x.{agg.ViewProperty}_Sum)");
                    selectParts.Add($"{agg.ViewProperty}_Count = g.Sum(x => x.{agg.ViewProperty}_Count)");
                    // TASK-151 (SH-M397): as double, or an integer column averaged 10 and 15 to 12. TASK-906: null over no
                    // non-null value, as LINQ's Average is.
                    selectParts.Add($"{agg.ViewProperty} = g.Sum(x => x.{agg.ViewProperty}_Count) == 0 ? (double?)null : (double)g.Sum(x => x.{agg.ViewProperty}_Sum) / (double)g.Sum(x => x.{agg.ViewProperty}_Count)");
                    break;
                case AggregateFunction.Min:
                case AggregateFunction.Max:
                    selectParts.Add($"{agg.ViewProperty} = {NonNullExtreme(agg)}");
                    break;
            }
        }

        sb.Append(string.Join(", ", selectParts));
        sb.Append(" }");

        return sb.ToString();
    }

    /// <summary>
    /// TASK-906: a MIN or MAX over the non-null values only, null when there is none, as LINQ's <c>Min</c> / <c>Max</c> over a
    /// nullable member answer. The index's <c>g.Min</c> compared a null too: the MIN of {3, null} was null (measured), and a
    /// group whose values mixed nulls with numbers could fail to reduce at all. A reduce result is reduced again, so its own
    /// null is skipped the same way.
    /// <para>
    /// TASK-907: a string is taken in Ordinal order (UTF-16 code units), as the store's <c>Aggregate</c> takes it by default
    /// (the user's decision, 2026-11-10), through <see cref="string.CompareOrdinal(string, string)"/>. The index's own
    /// <c>Min</c> / <c>Max</c> compares the stored UTF-8 bytes, code-point order (measured: U+FF5E below U+1F600, where
    /// UTF-16 puts the surrogate pair first).
    /// </para>
    /// </summary>
    private static string NonNullExtreme(AggregateClause agg)
    {
        var function = agg.Function == AggregateFunction.Min ? "Min" : "Max";
        var value = $"x.{agg.ViewProperty}";
        var source = agg.SourceProperty == null ? null : agg.SourceType.GetProperty(agg.SourceProperty)?.PropertyType;
        if (source == typeof(string))
        {
            var keeps = agg.Function == AggregateFunction.Min ? "<=" : ">=";
            return $"g.Any(x => {value} != null) ? g.Where(x => {value} != null).Select(x => (string){value})"
                   + $".Aggregate((a, b) => string.CompareOrdinal(a, b) {keeps} 0 ? a : b) : null";
        }
        return $"g.Any(x => {value} != null) ? g.Where(x => {value} != null).{function}(x => {value}) : null";
    }

    private static InvalidOperationException MissingSource(AggregateClause agg)
        => new($"Aggregate {agg.Function} on '{agg.ViewProperty}' names no source property.");

    private static string FindViewPropertyForGroupBy(GroupByClause grp, ViewDefinition definition)
    {
        // Try to find a matching field selector
        foreach (var field in definition.Fields)
        {
            if (field.SourceType == grp.SourceType && field.SourceProperty == grp.PropertyName)
            {
                return field.ViewProperty;
            }
        }

        // TASK-180, SH-L360: ViewDefinitionBuilder refuses a group key nobody selects (TASK-151), so this is unreachable
        // through it. It returned the source property name, a reduce key the map never emitted; it refuses now (rule 53).
        throw new InvalidOperationException(
            $"GroupBy field '{grp.PropertyName}' is not selected into a view property, so the index cannot reduce by it.");
    }
}
