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
        /// The refusal of an operation the opt-in layout does not have yet (EPIC-026): a declared model is never read, updated
        /// or deleted in the original layout as if its declaration were honoured (rule 55).
        /// </summary>
        public static void RequireBuilt<T>(string operation)
        {
            if (InfluxPointLayout.For(typeof(T)).PerEntitySeries) return;
            throw new NotSupportedException(
                $"{typeof(T).Name} declares the opt-in InfluxDB layout ([InfluxTimestamp]); {operation} in that layout is not built "
                + "yet (EPIC-026). Writes are.");
        }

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
