using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Birko.Data.EventSourcing.Events
{
    /// <summary>TASK-1082 (FEATURE-025 D7): what an event's data holds.</summary>
    public enum EventPayloadKind
    {
        /// <summary>The whole entity (every event written before FEATURE-025).</summary>
        Full,
        /// <summary>Only what changed (an <c>EntityDiff</c>, TASK-1081).</summary>
        Diff,
        /// <summary>A periodic full copy written in change mode, so a rebuild need not start at the first event (D2).</summary>
        Snapshot,
    }

    /// <summary>TASK-1082 (FEATURE-025 D11): the write an event records, kept apart from its type once a cause names it.</summary>
    public enum EventOperation
    {
        Created,
        Updated,
        Deleted,
    }

    /// <summary>
    /// TASK-1082 (FEATURE-025 D8, D11): why a write happened: a named cause ("RPO import"), the parameters marked for recording
    /// and the caller's context (batch, file, user agent). Values are text, so the shape does not depend on any type.
    /// </summary>
    public sealed class EventCause
    {
        /// <summary>
        /// TASK-1164: this run of the cause, so two runs of one name ("RPO import" every day) are told apart. Given when the
        /// cause opens; null on events written before TASK-1164.
        /// </summary>
        public Guid? Id { get; set; }

        /// <summary>TASK-1164: when the cause opened (UTC); the events it wrote occur at or after it. Null before TASK-1164.</summary>
        public DateTime? StartedAt { get; set; }

        public string Name { get; set; } = string.Empty;
        public Dictionary<string, string?> Parameters { get; set; } = new(StringComparer.Ordinal);
        public Dictionary<string, string?> Context { get; set; } = new(StringComparer.Ordinal);
    }

    /// <summary>
    /// TASK-1082 (FEATURE-025 D7, D11): the one shape of an event's <see cref="IEvent.Metadata"/>, with its one reader
    /// (<see cref="Read"/>) and one writer (<see cref="Write"/>). The JSON format is fixed here (System.Text.Json, camelCase,
    /// enums as camelCase text), independent of the serializer a wrapper uses for the event data, because it is stored:
    /// <c>{"payload":"diff","operation":"updated","cause":{"name":"RPO import","parameters":{...},"context":{...}}}</c>.
    /// <para>
    /// An event whose metadata is null or empty (every event written before FEATURE-025) reads as a full entity whose
    /// operation is its event type. Metadata that is not this shape is refused by name: the payload kind of such an event
    /// cannot be known, and guessing it would rebuild an entity from the wrong data.
    /// </para>
    /// </summary>
    public sealed class EventMetadata
    {
        private static readonly JsonSerializerOptions Options = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
        };

        /// <summary>What the event's data holds.</summary>
        public EventPayloadKind Payload { get; set; } = EventPayloadKind.Full;

        /// <summary>The write the event records; null on a legacy event whose type is not an operation.</summary>
        public EventOperation? Operation { get; set; }

        /// <summary>Why it happened, when the write ran inside a named cause (D8).</summary>
        public EventCause? Cause { get; set; }

        /// <summary>
        /// TASK-1166: the entity type the event belongs to (its full name), written with a cause, so the events of different
        /// stores sharing one event store are told apart when a cause is undone. Null before TASK-1166.
        /// </summary>
        public string? Entity { get; set; }

        /// <summary>The metadata as stored.</summary>
        public static string Write(EventMetadata metadata)
        {
            if (metadata == null) throw new ArgumentNullException(nameof(metadata));
            return JsonSerializer.Serialize(metadata, Options);
        }

        /// <summary>
        /// The metadata of <paramref name="event"/>: its stored shape, or for an event with none, a full entity whose
        /// operation is its event type (<c>Created</c> / <c>Updated</c> / <c>Deleted</c>, else null).
        /// </summary>
        /// <exception cref="FormatException">The metadata is not this shape.</exception>
        public static EventMetadata Read(IEvent @event)
        {
            if (@event == null) throw new ArgumentNullException(nameof(@event));
            return Read(@event.Metadata, @event.EventType,
                $"event {@event.EventGuid} (aggregate {@event.AggregateGuid}, version {@event.Version})");
        }

        /// <summary>
        /// TASK-1088: the same reading from an event's raw <paramref name="metadata"/> and <paramref name="eventType"/>, for a
        /// copy of an event that is not an <see cref="IEvent"/> (the event bus's <c>DomainEventPublished</c>).
        /// <paramref name="describe"/> names the event in the refusal.
        /// </summary>
        /// <exception cref="FormatException">The metadata is not this shape.</exception>
        public static EventMetadata Read(string? metadata, string? eventType, string describe)
        {
            if (string.IsNullOrWhiteSpace(metadata))
                return new EventMetadata { Payload = EventPayloadKind.Full, Operation = OperationOf(eventType) };
            try
            {
                using var document = JsonDocument.Parse(metadata);
                if (document.RootElement.ValueKind != JsonValueKind.Object || !document.RootElement.TryGetProperty("payload", out _))
                    throw NotOurs(describe, null);
                return document.RootElement.Deserialize<EventMetadata>(Options) ?? throw NotOurs(describe, null);
            }
            catch (JsonException ex)
            {
                throw NotOurs(describe, ex);
            }
        }

        /// <summary>The operation an event type names, as the wrappers write it, or null.</summary>
        public static EventOperation? OperationOf(string? eventType) => eventType switch
        {
            "Created" => EventOperation.Created,
            "Updated" => EventOperation.Updated,
            "Deleted" => EventOperation.Deleted,
            _ => null,
        };

        private static FormatException NotOurs(string describe, Exception? inner)
            => new($"The metadata of {describe} is not Birko event metadata, so what its data holds is unknown. (TASK-1082)", inner);
    }
}
