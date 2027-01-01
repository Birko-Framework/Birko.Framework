using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Birko.Data.InfluxDB.Attributes;

namespace Birko.Data.InfluxDB.Stores
{
    /// <summary>
    /// TASK-1180 (EPIC-026, the user's decision in TASK-910): how one model type is laid out as InfluxDB points, resolved once
    /// per type. The one producer every read and write path asks, as <c>DataBase.LoadIndexes</c> is for a SQL table.
    /// </summary>
    public sealed class InfluxPointLayout
    {
        private static readonly ConcurrentDictionary<Type, InfluxPointLayout> Cache = new();

        private InfluxPointLayout(Type model, PropertyInfo? timestamp, IReadOnlyList<PropertyInfo> tags, IReadOnlyList<PropertyInfo> fields)
        {
            Model = model;
            Timestamp = timestamp;
            Tags = tags;
            Fields = fields;
        }

        /// <summary>The model type this layout describes.</summary>
        public Type Model { get; }

        /// <summary>
        /// True for the original layout: the entity id is a tag (one series per entity) and the point's time is the write
        /// time. A model that declares no <see cref="InfluxTimestampAttribute"/> keeps it.
        /// </summary>
        public bool PerEntitySeries => Timestamp == null;

        /// <summary>The property whose value is the point's timestamp; null in the original layout.</summary>
        public PropertyInfo? Timestamp { get; }

        /// <summary>The properties written as tags in the opt-in layout; empty in the original layout.</summary>
        public IReadOnlyList<PropertyInfo> Tags { get; }

        /// <summary>The properties written as fields, the id excluded (in the opt-in layout the id is written as a field too).</summary>
        public IReadOnlyList<PropertyInfo> Fields { get; }

        /// <summary>The layout of <paramref name="model"/>, resolved once and cached.</summary>
        /// <exception cref="InvalidOperationException">The declaration is invalid; the message names the property.</exception>
        public static InfluxPointLayout For(Type model)
        {
            ArgumentNullException.ThrowIfNull(model);
            return Cache.GetOrAdd(model, Resolve);
        }

        private static InfluxPointLayout Resolve(Type model)
        {
            var properties = model.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanRead).ToList();
            var timestamps = properties.Where(p => p.IsDefined(typeof(InfluxTimestampAttribute), true)).ToList();
            var tags = properties.Where(p => p.IsDefined(typeof(InfluxTagAttribute), true)).ToList();

            if (timestamps.Count > 1)
                throw Refuse(model, $"declares [InfluxTimestamp] on {string.Join(" and ", timestamps.Select(p => p.Name))}; a point has one timestamp.");

            var timestamp = timestamps.SingleOrDefault();
            if (timestamp != null && timestamp.PropertyType != typeof(DateTime) && timestamp.PropertyType != typeof(DateTimeOffset))
                throw Refuse(model, $"declares [InfluxTimestamp] on {timestamp.Name}, a {timestamp.PropertyType.Name}; it must be a non-nullable DateTime or DateTimeOffset, because every point has a time.");

            if (timestamp == null && tags.Count > 0)
                throw Refuse(model, $"declares [InfluxTag] on {string.Join(", ", tags.Select(p => p.Name))} but no [InfluxTimestamp]; tags apply only to the opt-in layout, so they would be ignored.");

            foreach (var tag in tags)
            {
                if (tag.Name == nameof(Birko.Data.Models.AbstractModel.Guid))
                    throw Refuse(model, "declares [InfluxTag] on Guid; in the opt-in layout the id is a field, so it does not make one series per entity.");
                var type = Nullable.GetUnderlyingType(tag.PropertyType) ?? tag.PropertyType;
                if (type != typeof(string) && type != typeof(bool) && type != typeof(Guid) && !type.IsEnum)
                    throw Refuse(model, $"declares [InfluxTag] on {tag.Name}, a {type.Name}; a tag is a string, an enum, a bool or a Guid.");
            }

            var fields = properties
                .Where(p => p.Name != nameof(Birko.Data.Models.AbstractModel.Guid) && p != timestamp && !tags.Contains(p))
                .ToList();
            return new InfluxPointLayout(model, timestamp, tags, fields);
        }

        private static InvalidOperationException Refuse(Type model, string reason)
            => new($"InfluxDB layout of {model.Name}: {reason}");
    }
}
