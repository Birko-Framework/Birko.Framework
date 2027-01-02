using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using InfluxDB.Client.Api.Domain;
using InfluxDB.Client.Writes;

namespace Birko.Data.InfluxDB.Stores
{
    /// <summary>
    /// How a model becomes a point, in the layout <see cref="InfluxPointLayout"/> resolves for it — the one producer both stores
    /// write through (TASK-1181).
    /// <list type="bullet">
    /// <item>The original layout (no declaration): the id is a tag, so every entity is its own series; every other property is
    /// a field; the point's time is the write time.</item>
    /// <item>The opt-in layout (<see cref="InfluxTimestampAttribute"/>): the declared tags are tags, the id and every other
    /// property are fields, and the declared timestamp is the point's time.</item>
    /// </list>
    /// </summary>
    public static class InfluxPoints
    {
        /// <summary>The point for <paramref name="model"/> in its type's layout.</summary>
        /// <exception cref="InvalidOperationException">The declared timestamp is a <see cref="DateTime"/> of unspecified kind.</exception>
        public static PointData ToPoint<T>(T model, string measurement) where T : Birko.Data.Models.AbstractModel
        {
            ArgumentNullException.ThrowIfNull(model);
            var layout = InfluxPointLayout.For(typeof(T));
            if (layout.PerEntitySeries)
            {
                var original = PointData.Measurement(measurement)
                    .Tag("Guid", model.Guid?.ToString() ?? string.Empty)
                    .Timestamp(DateTime.UtcNow, WritePrecision.Ns);
                var properties = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                    .Where(p => p.Name != "Guid" && p.CanRead);
                return properties.Aggregate(original, (point, prop) => AddField(point, prop, model));
            }

            var declared = PointData.Measurement(measurement).Timestamp(TimeOf(layout, model), WritePrecision.Ns);
            foreach (var tag in layout.Tags)
            {
                var value = TagValue(tag, model);
                if (value != null) declared = declared.Tag(tag.Name, value);
            }
            declared = declared.Field("Guid", model.Guid?.ToString() ?? string.Empty);
            return layout.Fields.Aggregate(declared, (point, prop) => AddField(point, prop, model));
        }

        /// <summary>
        /// Refuses a batch of opted-in models in which two have the same tag values and timestamp: they would be one point, and
        /// the later would silently replace the earlier (measured in TASK-910). Nothing in a refused batch is written. A model
        /// in the original layout is never refused, because its id is a tag.
        /// </summary>
        /// <exception cref="ArgumentException">Two items share a point; the message names both, the tags and the time.</exception>
        public static void RequireDistinctPoints<T>(IReadOnlyList<T> models) where T : Birko.Data.Models.AbstractModel
        {
            ArgumentNullException.ThrowIfNull(models);
            var layout = InfluxPointLayout.For(typeof(T));
            if (layout.PerEntitySeries) return;

            var seen = new Dictionary<string, int>(StringComparer.Ordinal);
            for (var i = 0; i < models.Count; i++)
            {
                var key = PointKey(layout, models[i]);
                if (seen.TryGetValue(key, out var first))
                {
                    throw new ArgumentException(
                        $"InfluxDB write of {typeof(T).Name}: items {first} ({models[first].Guid}) and {i} ({models[i].Guid}) have the "
                        + $"same tags and timestamp ({key}), so they are one point and the second would replace the first. "
                        + "Nothing was written.", nameof(models));
                }
                seen[key] = i;
            }
        }

        /// <summary>
        /// TASK-1183: refuses to remove the point of <paramref name="guid"/> by <paramref name="key"/> when the delete would also
        /// remove another entity's point: a tag the point leaves empty cannot be named in a delete predicate, so any point at the
        /// same time with the same present tags matches it. <paramref name="idsUnderKey"/> are the ids found under the key.
        /// </summary>
        public static void RequireOnly<T>(Key key, Guid guid, IEnumerable<string?>? idsUnderKey)
        {
            var others = (idsUnderKey ?? Enumerable.Empty<string?>())
                .Where(id => id != null && id != guid.ToString()).Distinct().ToList();
            if (others.Count == 0) return;
            var tags = string.Join(", ", key.Tags.Select(t => $"{t.Key}={t.Value}"));
            throw new InvalidOperationException(
                $"The InfluxDB point of {typeof(T).Name} {guid} ({tags} at {key.Time:o}) cannot be removed alone: a tag it leaves "
                + $"empty cannot be named in a delete, and {others.Count} other point(s) share its time and tags "
                + $"({string.Join(", ", others)}). Nothing was changed.");
        }

        /// <summary>
        /// TASK-1183: what identifies a point of the opt-in layout, besides its measurement: its time and its tags. Only the
        /// tags that are present are listed (a null or empty tag is left off the point).
        /// </summary>
        public sealed record Key(DateTime Time, IReadOnlyDictionary<string, string> Tags)
        {
            /// <summary>Whether the two keys name the same point.</summary>
            public bool SameAs(Key other)
                => Time == other.Time && Tags.Count == other.Tags.Count
                   && Tags.All(t => other.Tags.TryGetValue(t.Key, out var v) && v == t.Value);

            /// <summary>Whether a delete by this key (its time and present tags) would also remove a point with <paramref name="other"/>.</summary>
            public bool Covers(Key other)
                => Time == other.Time && Tags.All(t => other.Tags.TryGetValue(t.Key, out var v) && v == t.Value);
        }

        /// <summary>The key <paramref name="model"/> is written under.</summary>
        public static Key KeyOf<T>(T model) where T : Birko.Data.Models.AbstractModel
        {
            var layout = InfluxPointLayout.For(typeof(T));
            var tags = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var tag in layout.Tags)
            {
                var value = TagValue(tag, model);
                if (value != null) tags[tag.Name] = value;
            }
            return new Key(TimeOf(layout, model), tags);
        }

        /// <summary>The key of a stored point, read from a record of the read by id.</summary>
        public static Key KeyOf<T>(global::InfluxDB.Client.Core.Flux.Domain.FluxRecord record)
        {
            var layout = InfluxPointLayout.For(typeof(T));
            var time = record.GetTimeInDateTime()
                ?? throw new InvalidOperationException($"A stored point of {typeof(T).Name} has no _time.");
            var tags = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var tag in layout.Tags)
                if (record.Values.TryGetValue(tag.Name, out var value) && value is string text && text.Length > 0)
                    tags[tag.Name] = text;
            return new Key(DateTime.SpecifyKind(time, DateTimeKind.Utc), tags);
        }

        /// <summary>
        /// Whether a delete by <paramref name="key"/> names exactly one series: every declared tag is present. With a tag
        /// absent, the predicate (which cannot say "absent") also matches a point that has that tag, at the same time.
        /// </summary>
        public static bool IsExact<T>(Key key) => key.Tags.Count == InfluxPointLayout.For(typeof(T)).Tags.Count;

        /// <summary>The delete predicate of the point <paramref name="key"/> names: measurement and present tags.</summary>
        public static string DeletePredicate(string measurement, Key key)
            => string.Join(" AND ", new[] { $"_measurement=\"{Escape(measurement)}\"" }
                .Concat(key.Tags.OrderBy(t => t.Key, StringComparer.Ordinal).Select(t => $"{t.Key}=\"{Escape(t.Value)}\"")));

        /// <summary>
        /// The Flux that lists the ids (<c>Guid</c> fields) of every point a delete by <paramref name="key"/> would remove: its
        /// instant, its measurement and its present tags.
        /// </summary>
        public static string IdsUnderKey(string bucket, string measurement, Key key)
        {
            var tags = string.Concat(key.Tags.OrderBy(t => t.Key, StringComparer.Ordinal)
                .Select(t => $" and r.{t.Key} == \"{Escape(t.Value)}\""));
            return $"from(bucket: \"{Escape(bucket)}\") "
                   + $"|> range(start: {Rfc3339(key.Time)}, stop: {Rfc3339(key.Time.AddTicks(1))}) "
                   + $"|> filter(fn: (r) => r._measurement == \"{Escape(measurement)}\"{tags} and r._field == \"Guid\") "
                   + "|> group() |> keep(columns: [\"_value\"])";
        }

        private static string Rfc3339(DateTime utc) => utc.ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'", CultureInfo.InvariantCulture);

        private static string Escape(string value) => value.Replace("\\", "\\\\").Replace("\"", "\\\"");

        private static string PointKey<T>(InfluxPointLayout layout, T model)
        {
            var tags = layout.Tags.Select(t => $"{t.Name}={TagValue(t, model) ?? "(none)"}");
            var time = TimeOf(layout, model).ToString("o", CultureInfo.InvariantCulture);
            return string.Join(", ", tags.Append($"time={time}"));
        }

        private static DateTime TimeOf<T>(InfluxPointLayout layout, T model)
        {
            var property = layout.Timestamp!;
            var value = property.GetValue(model);
            if (value is DateTimeOffset offset) return offset.UtcDateTime;
            var time = (DateTime)value!;
            return time.Kind switch
            {
                DateTimeKind.Utc => time,
                DateTimeKind.Local => time.ToUniversalTime(),
                _ => throw new InvalidOperationException(
                    $"{typeof(T).Name}.{property.Name} is the point's timestamp and is a DateTime of unspecified kind, so the "
                    + "instant it names is unknown. Give it DateTimeKind.Utc (or Local), or declare it a DateTimeOffset."),
            };
        }

        /// <summary>A tag's value as written; null (the tag is left off) for a null or empty value.</summary>
        private static string? TagValue<T>(PropertyInfo tag, T model)
        {
            var value = tag.GetValue(model);
            var text = value switch
            {
                null => null,
                bool b => b ? "true" : "false",
                _ => value.ToString(),
            };
            return string.IsNullOrEmpty(text) ? null : text;
        }

        private static PointData AddField<T>(PointData point, PropertyInfo prop, T model)
        {
            var value = prop.GetValue(model);
            if (value == null) return point;

            var propType = Nullable.GetUnderlyingType(prop.PropertyType) ?? prop.PropertyType;
            if (propType == typeof(string)) return point.Field(prop.Name, (string)value);
            if (propType == typeof(int)) return point.Field(prop.Name, (int)value);
            if (propType == typeof(long)) return point.Field(prop.Name, (long)value);
            if (propType == typeof(float)) return point.Field(prop.Name, (float)value);
            if (propType == typeof(double)) return point.Field(prop.Name, (double)value);
            if (propType == typeof(decimal)) return point.Field(prop.Name, (double)(decimal)value);
            if (propType == typeof(bool)) return point.Field(prop.Name, (bool)value);
            if (propType == typeof(DateTime)) return point.Field(prop.Name, ((DateTime)value).ToString("o"));
            return point.Field(prop.Name, value.ToString());
        }
    }
}
