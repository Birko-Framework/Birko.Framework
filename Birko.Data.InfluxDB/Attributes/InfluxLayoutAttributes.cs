using System;

namespace Birko.Data.InfluxDB.Attributes
{
    /// <summary>
    /// TASK-1180 (EPIC-026): opts a model into the InfluxDB store's point layout where the entity id is a field, the
    /// <see cref="InfluxTagAttribute"/> properties are the tags, and this property is the point's timestamp. Exactly one
    /// non-nullable <see cref="DateTime"/> or <see cref="DateTimeOffset"/> property may carry it. A model without it keeps the
    /// store's original layout (the id as a tag, one series per entity, the write time as the timestamp).
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
    public sealed class InfluxTimestampAttribute : Attribute
    {
    }

    /// <summary>
    /// TASK-1180 (EPIC-026): in a model opted in with <see cref="InfluxTimestampAttribute"/>, this property is written as a
    /// tag (string, enum, bool or Guid). Keep the set of values small: every distinct combination of tag values is a series.
    /// Two entities with the same tag values and the same timestamp are one InfluxDB point.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
    public sealed class InfluxTagAttribute : Attribute
    {
    }
}
