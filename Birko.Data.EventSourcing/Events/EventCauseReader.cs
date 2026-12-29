using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Birko.Data.EventSourcing.Events
{
    /// <summary>
    /// TASK-1164 (FEATURE-025 D13, the prefactor of undo): the events one cause wrote, across every aggregate, on any event
    /// store. Built on the stores' own <c>ReadAllFrom</c> from the cause's start time, filtered to the cause's id, so every
    /// store answers it with no change to its contract. Order: as <c>ReadAllFrom</c> returns them, by occurrence time, then
    /// aggregate and version, so each aggregate's events are in version order.
    /// <para>
    /// It reads every event written since the cause started, from all causes, and keeps this one's: cost grows with what was
    /// written since, not with the cause. A cause opened before TASK-1164 has no id and cannot be found this way.
    /// </para>
    /// </summary>
    public static class EventCauseReader
    {
        /// <summary>
        /// Read from this long before the start: a store may keep occurrence times less precisely than the start time (MongoDB
        /// keeps milliseconds), so an event written in the cause's first instant can be stored just before it. Events of other
        /// causes in that window are filtered out by id like any other.
        /// </summary>
        public static readonly TimeSpan Slack = TimeSpan.FromSeconds(1);

        /// <summary>The events written inside the cause with <paramref name="causeId"/>, which started at <paramref name="startedAt"/>.</summary>
        public static async Task<IReadOnlyList<IEvent>> ReadCauseAsync(this IAsyncEventStore store, Guid causeId, DateTime startedAt, CancellationToken cancellationToken = default)
        {
            if (store == null) throw new ArgumentNullException(nameof(store));
            return Of(await store.ReadAllFromAsync(startedAt - Slack, cancellationToken).ConfigureAwait(false), causeId);
        }

        /// <summary>The events written inside <paramref name="cause"/>, as read from an event's metadata.</summary>
        public static Task<IReadOnlyList<IEvent>> ReadCauseAsync(this IAsyncEventStore store, EventCause cause, CancellationToken cancellationToken = default)
        {
            var (id, started) = Identify(cause);
            return store.ReadCauseAsync(id, started, cancellationToken);
        }

        /// <summary>The events written inside the cause with <paramref name="causeId"/>, which started at <paramref name="startedAt"/>.</summary>
        public static IReadOnlyList<IEvent> ReadCause(this IEventStore store, Guid causeId, DateTime startedAt)
        {
            if (store == null) throw new ArgumentNullException(nameof(store));
            return Of(store.ReadAllFrom(startedAt - Slack), causeId);
        }

        /// <summary>The events written inside <paramref name="cause"/>, as read from an event's metadata.</summary>
        public static IReadOnlyList<IEvent> ReadCause(this IEventStore store, EventCause cause)
        {
            var (id, started) = Identify(cause);
            return store.ReadCause(id, started);
        }

        private static (Guid Id, DateTime StartedAt) Identify(EventCause cause)
        {
            if (cause == null) throw new ArgumentNullException(nameof(cause));
            if (cause.Id is not { } id || cause.StartedAt is not { } started)
                throw new InvalidOperationException($"Cause '{cause.Name}' has no id or start time: it was recorded before causes had them, so its events cannot be told from another run's. (TASK-1164)");
            return (id, started);
        }

        private static IReadOnlyList<IEvent> Of(IEnumerable<IEvent> events, Guid causeId)
            => events.Where(e => !string.IsNullOrWhiteSpace(e.Metadata) && EventMetadata.Read(e).Cause?.Id == causeId).ToList();
    }
}
