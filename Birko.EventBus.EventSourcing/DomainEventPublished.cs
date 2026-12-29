using System;
using DomainEvent = Birko.Data.EventSourcing.Events.IEvent;

namespace Birko.EventBus.EventSourcing
{
    /// <summary>
    /// Event bus event raised when a domain event is appended to the event store.
    /// Wraps the domain event from the event sourcing layer so it can be
    /// published through the event bus to other modules/services.
    /// </summary>
    public sealed record DomainEventPublished : EventBase
    {
        /// <summary>
        /// The aggregate ID this domain event relates to.
        /// </summary>
        public Guid AggregateGuid { get; init; }

        /// <summary>
        /// The aggregate version after this event.
        /// </summary>
        public long Version { get; init; }

        /// <summary>
        /// The domain event type descriptor (e.g., "Created", "Updated", "Deleted").
        /// </summary>
        public string DomainEventType { get; init; } = string.Empty; // SH-L125: the parameterless ctor left it null

        /// <summary>
        /// The serialized event data from the domain event.
        /// </summary>
        public string EventData { get; init; } = string.Empty; // SH-L125

        /// <summary>
        /// Optional metadata from the domain event.
        /// </summary>
        public string? Metadata { get; init; }

        /// <summary>
        /// The user who caused the domain event, if tracked.
        /// </summary>
        public Guid? UserGuid { get; init; }

        public override string Source => "event-sourcing";

        /// <summary>
        /// Creates a DomainEventPublished from an event sourcing domain event.
        /// </summary>
        public DomainEventPublished(DomainEvent domainEvent)
        {
            if (domainEvent is null) throw new ArgumentNullException(nameof(domainEvent));

            AggregateGuid = domainEvent.AggregateGuid;
            Version = domainEvent.Version;
            DomainEventType = domainEvent.EventType;
            EventData = domainEvent.EventData;
            Metadata = domainEvent.Metadata;
            UserGuid = domainEvent.UserGuid;

            // CR-M186: preserve the domain event's original timestamp and identity instead of letting
            // EventBase stamp the current wall-clock time and a fresh Guid. During replay
            // (EventReplayService) this keeps projections/read models seeing the historical event time
            // and the stable EventId, so time-ordered and idempotent (dedup-by-EventId) rebuilds work.
            OccurredAt = domainEvent.OccurredAt;
            EventGuid = domainEvent.EventGuid;
        }

        /// <summary>
        /// Parameterless constructor for deserialization.
        /// </summary>
        public DomainEventPublished() { }

        /// <summary>
        /// TASK-1088 (FEATURE-025 D7; the user's decision: the event as it is, with typed readers): what this event holds
        /// (full, diff or snapshot), its operation and its cause. An event with no metadata (a store in full mode, or any
        /// event written before FEATURE-025) reads as a full entity whose operation is its type. A method, not a property, so
        /// a distributed bus's message is unchanged.
        /// </summary>
        public Birko.Data.EventSourcing.Events.EventMetadata GetMetadata()
            => Birko.Data.EventSourcing.Events.EventMetadata.Read(Metadata, DomainEventType, $"event {EventGuid} (aggregate {AggregateGuid}, version {Version})");

        /// <summary>TASK-1088: the changes a diff event holds. Refused for a full or snapshot event: read its entity instead.</summary>
        public Birko.Data.EventSourcing.Diffs.EntityDiff ReadDiff(Birko.Serialization.ISerializer? serializer = null)
        {
            if (GetMetadata().Payload != Birko.Data.EventSourcing.Events.EventPayloadKind.Diff)
                throw new InvalidOperationException($"Event {Version} of aggregate {AggregateGuid} holds a whole entity, not a diff: use ReadEntity. (TASK-1088)");
            return (serializer ?? new Birko.Serialization.Json.SystemJsonSerializer()).Deserialize<Birko.Data.EventSourcing.Diffs.EntityDiff>(EventData)
                ?? throw new InvalidOperationException($"Event {Version} of aggregate {AggregateGuid} has no diff data. (TASK-1088)");
        }

        /// <summary>
        /// TASK-1088: the entity a full or snapshot event holds (the store's serializer by default: System.Text.Json). Refused for
        /// a diff event: read its diff, or rebuild the entity from the history.
        /// </summary>
        public T? ReadEntity<T>(Birko.Serialization.ISerializer? serializer = null)
        {
            if (GetMetadata().Payload == Birko.Data.EventSourcing.Events.EventPayloadKind.Diff)
                throw new InvalidOperationException($"Event {Version} of aggregate {AggregateGuid} holds a diff, not a whole entity: use ReadDiff, or rebuild from the history. (TASK-1088)");
            return (serializer ?? new Birko.Serialization.Json.SystemJsonSerializer()).Deserialize<T>(EventData);
        }
    }
}
