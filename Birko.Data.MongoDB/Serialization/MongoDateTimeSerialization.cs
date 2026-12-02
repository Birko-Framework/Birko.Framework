using System;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Bson.Serialization.Conventions;
using MongoDB.Bson.Serialization.Serializers;

namespace Birko.Data.MongoDB.Serialization
{
    /// <summary>
    /// How Birko stores a <see cref="DateTime"/> on MongoDB (TASK-1045): an <see cref="DateTimeKind.Unspecified"/> value is
    /// stored as the clock reading it was given, not shifted by the writing machine's time zone.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The driver's default <see cref="DateTimeSerializer"/> takes an <see cref="DateTimeKind.Unspecified"/> value as the
    /// writing machine's <b>local</b> time and converts it to UTC. On a UTC+1 machine 10:00 was stored and read back as
    /// 09:00 (08:00 in summer), while every other Birko backend keeps 10:00 (measured 2026-12-02 against SQLite,
    /// PostgreSQL, MySQL, SQL Server, RavenDB, Cosmos DB, Elasticsearch, InMemory, JSON and XML). The same model therefore
    /// stored different values depending on where it was written, and only off UTC, which is why CI never saw it.
    /// </para>
    /// <para>
    /// The user's decision (2026-12-02): store as given, read back as before. So an <see cref="DateTimeKind.Unspecified"/>
    /// value, which names no zone, is stored as UTC with the same components; a <see cref="DateTimeKind.Local"/> value,
    /// which does name one, is converted to UTC as the driver did; a <see cref="DateTimeKind.Utc"/> value is stored as it
    /// is; and every value reads back <see cref="DateTimeKind.Utc"/>, as it always has on MongoDB. A value written from
    /// <c>DateTime.UtcNow</c>, and every value written on a UTC machine, is stored and read exactly as before. Reading back
    /// <see cref="DateTimeKind.Unspecified"/>, as SQL does, was measured to break the instants a model stamps from
    /// <c>UtcNow</c> without marking them (an event's <c>OccurredAt</c>): their <c>ToUniversalTime()</c> shifted.
    /// </para>
    /// </remarks>
    public sealed class BirkoDateTimeSerializer : SerializerBase<DateTime>
    {
        /// <summary>The one instance; the serializer has no options.</summary>
        public static BirkoDateTimeSerializer Instance { get; } = new();

        private BirkoDateTimeSerializer() { }

        public override void Serialize(BsonSerializationContext context, BsonSerializationArgs args, DateTime value)
        {
            var utc = value.Kind switch
            {
                DateTimeKind.Utc => value,
                DateTimeKind.Local => value.ToUniversalTime(),
                _ => DateTime.SpecifyKind(value, DateTimeKind.Utc),
            };
            context.Writer.WriteDateTime(BsonUtils.ToMillisecondsSinceEpoch(utc));
        }

        // The driver's reader accepts every representation a stored date may have (BSON date, Int64, string,
        // {DateTime, Ticks}) and answers UTC, as reads always did.
        public override DateTime Deserialize(BsonDeserializationContext context, BsonDeserializationArgs args)
            => DateTimeSerializer.UtcInstance.Deserialize(context, args);
    }

    /// <summary>
    /// Puts <see cref="BirkoDateTimeSerializer"/> on every <see cref="DateTime"/> and <c>DateTime?</c> member a class map
    /// maps (TASK-1045), unless the member declares the driver's own <c>[BsonDateTimeOptions]</c>,
    /// <c>[BsonRepresentation]</c> or <c>[BsonSerializer]</c>, which win.
    /// </summary>
    internal sealed class BirkoDateTimeConvention : ConventionBase, IMemberMapConvention
    {
        public BirkoDateTimeConvention() : base("BirkoDateTime") { }

        public void Apply(BsonMemberMap memberMap)
        {
            var type = memberMap.MemberType;
            var nullable = type == typeof(DateTime?);
            if (type != typeof(DateTime) && !nullable) return;

            var member = memberMap.MemberInfo;
            if (member.IsDefined(typeof(BsonDateTimeOptionsAttribute), true)
                || member.IsDefined(typeof(BsonRepresentationAttribute), true)
                || member.IsDefined(typeof(BsonSerializerAttribute), true)) return;

            memberMap.SetSerializer(nullable
                ? new NullableSerializer<DateTime>(BirkoDateTimeSerializer.Instance)
                : BirkoDateTimeSerializer.Instance);
        }
    }
}
