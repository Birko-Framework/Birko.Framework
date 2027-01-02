using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Birko.Data.Stores;
using InfluxDB.Client.Core.Flux.Domain;

namespace Birko.Data.InfluxDB.Stores
{
    /// <summary>
    /// TASK-1188 (the user's decision at TASK-1184): native Flux aggregation for models in the opt-in layout, for exactly the
    /// queries a test proves answer as <see cref="AggregateHelper.LinqAggregate{T}"/> does, values, types and group keys
    /// included. Every other query keeps the in-memory path, which <see cref="Plan{T}"/> says by answering <c>null</c>.
    /// </summary>
    /// <remarks>
    /// <para>Native when the model declares the opt-in layout; the query has no filter, time bucket, ordering, limit or offset;
    /// every group-by member is a declared tag; and every aggregate is a Count, the Sum or Avg of an <c>int</c> or <c>long</c>
    /// field, or the Min or Max of an <c>int</c>, <c>long</c> or <c>double</c> field.</para>
    /// <para>A <c>double</c> Sum or Avg is not native: measured at TASK-1184, it differs from the in-memory answer in the last
    /// digits, because floating-point addition depends on the order of the values. TASK-906 removed the original layout's
    /// native aggregation for answering otherwise in 24 of 27 shapes; this is the narrow part that answers the same.</para>
    /// <para>Rows come in the server's order; the in-memory aggregate's order without an <c>OrderBy</c> is its read order, and
    /// neither is a promise.</para>
    /// </remarks>
    internal static class InfluxNativeAggregate
    {
        internal enum StepKind { Count, Sum, Min, Max, AvgSum, AvgCount }

        /// <summary>One Flux query of a native aggregate: one function over one field, grouped by the query's tags.</summary>
        internal sealed record Step(AggregateField Field, StepKind Kind, string Flux);

        /// <summary>The Flux queries of <paramref name="query"/>, or <c>null</c> when it is not one proven exact.</summary>
        public static IReadOnlyList<Step>? Plan<T>(string bucket, string measurement, AggregateQuery<T> query) where T : Models.AbstractModel
        {
            var layout = InfluxPointLayout.For(typeof(T));
            if (layout.PerEntitySeries) return null;
            if (query.Filter != null || !string.IsNullOrEmpty(query.TimeBucketInterval) || !string.IsNullOrEmpty(query.TimeColumn)
                || query.OrderBy != null || query.Limit != null || query.Offset != null || query.Aggregates.Count == 0)
                return null;
            var tags = layout.Tags.Select(t => t.Name).ToHashSet(StringComparer.Ordinal);
            if (query.GroupByFields.Any(g => !tags.Contains(g)) || query.GroupByFields.Distinct().Count() != query.GroupByFields.Count)
                return null;

            var steps = new List<Step>();
            foreach (var aggregate in query.Aggregates)
            {
                if (aggregate.Function == AggregateFunction.Count)
                {
                    // Every point carries its id as a field, and an entity is one point, so this counts the group's rows.
                    steps.Add(new Step(aggregate, StepKind.Count, Flux(bucket, measurement, "Guid", query.GroupByFields, "count")));
                    continue;
                }
                var field = layout.Fields.FirstOrDefault(f => f.Name == aggregate.SourcePropertyName);
                if (field == null) return null;
                var type = Nullable.GetUnderlyingType(field.PropertyType) ?? field.PropertyType;
                var integral = type == typeof(int) || type == typeof(long);
                switch (aggregate.Function)
                {
                    case AggregateFunction.Sum when integral:
                        steps.Add(new Step(aggregate, StepKind.Sum, Flux(bucket, measurement, field.Name, query.GroupByFields, "sum")));
                        break;
                    case AggregateFunction.Avg when integral:
                        steps.Add(new Step(aggregate, StepKind.AvgSum, Flux(bucket, measurement, field.Name, query.GroupByFields, "sum")));
                        steps.Add(new Step(aggregate, StepKind.AvgCount, Flux(bucket, measurement, field.Name, query.GroupByFields, "count")));
                        break;
                    case AggregateFunction.Min when integral || type == typeof(double):
                        steps.Add(new Step(aggregate, StepKind.Min, Flux(bucket, measurement, field.Name, query.GroupByFields, "min")));
                        break;
                    case AggregateFunction.Max when integral || type == typeof(double):
                        steps.Add(new Step(aggregate, StepKind.Max, Flux(bucket, measurement, field.Name, query.GroupByFields, "max")));
                        break;
                    default:
                        return null;
                }
            }
            return steps;
        }

        /// <summary>The rows of <paramref name="query"/> from the records each of its steps answered.</summary>
        public static IReadOnlyList<AggregateResult> Assemble<T>(AggregateQuery<T> query, IReadOnlyList<(Step Step, IReadOnlyList<FluxRecord> Records)> answers)
            where T : Models.AbstractModel
        {
            var layout = InfluxPointLayout.For(typeof(T));
            var keyProperties = query.GroupByFields.Select(g => layout.Tags.First(t => t.Name == g)).ToArray();
            var groups = new Dictionary<string, (object?[] Keys, Dictionary<string, object?> Values, Dictionary<string, long> AvgSums, Dictionary<string, long> AvgCounts)>(StringComparer.Ordinal);

            foreach (var (step, records) in answers)
            {
                foreach (var record in records)
                {
                    var raw = keyProperties.Select(p => record.Values.TryGetValue(p.Name, out var v) ? v as string : null).ToArray();
                    var id = string.Join("\u0001", raw.Select(v => v == null ? "\u0000" : "\u0002" + v));
                    if (!groups.TryGetValue(id, out var group))
                    {
                        group = (raw.Select((v, i) => KeyValue(keyProperties[i], v)).ToArray(), new Dictionary<string, object?>(),
                            new Dictionary<string, long>(), new Dictionary<string, long>());
                        groups[id] = group;
                    }
                    var value = record.GetValue();
                    var alias = step.Field.ResolvedAlias;
                    var property = PropertyOf(layout, step.Field);
                    switch (step.Kind)
                    {
                        case StepKind.Count: group.Values[alias] = checked((int)System.Convert.ToInt64(value, CultureInfo.InvariantCulture)); break;
                        case StepKind.Sum: group.Values[alias] = To(value, AggregateMath.ResultType(AggregateFunction.Sum, property!.PropertyType)); break;
                        case StepKind.Min:
                        case StepKind.Max: group.Values[alias] = To(value, Nullable.GetUnderlyingType(property!.PropertyType) ?? property.PropertyType); break;
                        case StepKind.AvgSum: group.AvgSums[alias] = System.Convert.ToInt64(value, CultureInfo.InvariantCulture); break;
                        case StepKind.AvgCount: group.AvgCounts[alias] = System.Convert.ToInt64(value, CultureInfo.InvariantCulture); break;
                    }
                }
            }

            // TASK-886: an ungrouped query is one group of every row, so over no rows it still answers one row.
            if (groups.Count == 0 && keyProperties.Length == 0)
                groups[""] = (Array.Empty<object?>(), new Dictionary<string, object?>(), new Dictionary<string, long>(), new Dictionary<string, long>());

            var results = new List<AggregateResult>();
            foreach (var group in groups.Values)
            {
                var row = new Dictionary<string, object?>();
                for (var i = 0; i < keyProperties.Length; i++) row[query.GroupByFields[i]] = group.Keys[i];
                foreach (var aggregate in query.Aggregates)
                {
                    var alias = aggregate.ResolvedAlias;
                    row[alias] = aggregate.Function switch
                    {
                        AggregateFunction.Count => group.Values.TryGetValue(alias, out var c) ? c : 0,
                        // As Enumerable.Average over int? / long?: the sum as a long, divided as a double; none is null.
                        AggregateFunction.Avg => group.AvgCounts.TryGetValue(alias, out var n) && n > 0 ? (double)group.AvgSums[alias] / n : null,
                        // A group with no value of the field: Sum answers 0 in its type (TASK-886), Min and Max null.
                        AggregateFunction.Sum => group.Values.TryGetValue(alias, out var s) ? s : AggregateMath.SumOfNoValues(PropertyOf(layout, aggregate)!.PropertyType),
                        _ => group.Values.TryGetValue(alias, out var m) ? m : null,
                    };
                }
                results.Add(new AggregateResult(row));
            }
            return results.AsReadOnly();
        }

        private static string Flux(string bucket, string measurement, string field, IReadOnlyList<string> groupBy, string function)
        {
            var columns = string.Join(", ", groupBy.Select(g => $"\"{g}\""));
            return $"from(bucket: \"{bucket}\") |> {InfluxReadPlan.WholeRange} "
                   + $"|> filter(fn: (r) => r._measurement == \"{measurement}\" and r._field == \"{field}\") "
                   + $"|> group(columns: [{columns}]) |> {function}()";
        }

        private static PropertyInfo? PropertyOf(InfluxPointLayout layout, AggregateField field)
            => layout.Fields.FirstOrDefault(f => f.Name == field.SourcePropertyName);

        /// <summary>A group key as the in-memory aggregate has it: the tag property's own value (null for a tag left off).</summary>
        private static object? KeyValue(PropertyInfo tag, string? text)
        {
            if (text == null) return null;
            var type = Nullable.GetUnderlyingType(tag.PropertyType) ?? tag.PropertyType;
            if (type == typeof(string)) return text;
            if (type.IsEnum) return Enum.Parse(type, text);
            if (type == typeof(bool)) return bool.Parse(text);
            if (type == typeof(Guid)) return Guid.Parse(text);
            throw new InvalidOperationException($"A tag of type {type.Name} cannot be a group key.");
        }

        /// <summary>The server's value in <paramref name="type"/>; a value out of its range throws, as the in-memory Sum does.</summary>
        private static object To(object? value, Type type)
        {
            if (value == null) throw new InvalidOperationException("The server answered an aggregate with no value.");
            return System.Convert.ChangeType(value, type, CultureInfo.InvariantCulture);
        }
    }
}
