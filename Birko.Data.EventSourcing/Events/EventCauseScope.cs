using System;
using System.Collections.Generic;
using System.Threading;
using Birko.Time;

namespace Birko.Data.EventSourcing.Events
{
    /// <summary>
    /// TASK-1086 (FEATURE-025 D8, D11): a named cause around a block of writes ("RPO import", batch 42, filing X). Every
    /// event a store wrapper writes inside it carries the cause, with no need to pass it to each save: its type is the
    /// cause's name and its metadata holds the operation, the payload kind and the cause (<see cref="EventMetadata"/>).
    /// <para>
    /// The cause flows across awaits and into work started inside the scope (an <see cref="AsyncLocal{T}"/>: tasks capture
    /// it when they start). Scopes nest, the innermost wins, and disposing a scope restores the cause around it. Outside
    /// every scope events are unchanged.
    /// </para>
    /// </summary>
    public static class EventCauseScope
    {
        private static readonly AsyncLocal<EventCause?> Ambient = new();

        /// <summary>The cause of writes made here, or null outside every scope.</summary>
        public static EventCause? Current => Ambient.Value;

        /// <summary>
        /// Opens a cause named <paramref name="name"/>, with the <paramref name="parameters"/> marked for recording and the
        /// caller's <paramref name="context"/>. Dispose the result to leave it.
        /// <para>
        /// TASK-1164: every cause gets an id (<paramref name="id"/>, or a new one) and its start time from
        /// <paramref name="clock"/> (the system clock by default), both recorded on its events, so
        /// <see cref="EventCauseReader"/> finds the events of exactly this run. Pass the clock the wrapped stores use when it
        /// is not the system clock: events are looked for from the start time on. A nested cause has its own id.
        /// </para>
        /// </summary>
        public static IDisposable Begin(string name, IReadOnlyDictionary<string, string?>? parameters = null, IReadOnlyDictionary<string, string?>? context = null,
            Guid? id = null, IDateTimeProvider? clock = null)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("A cause needs a name: it becomes the event type. (TASK-1086)", nameof(name));
            if (id == Guid.Empty) throw new ArgumentException("A cause id must not be empty: it is what tells two runs apart. (TASK-1164)", nameof(id));
            var cause = new EventCause { Id = id ?? Guid.NewGuid(), StartedAt = (clock ?? new SystemDateTimeProvider()).UtcNow, Name = name };
            foreach (var p in parameters ?? new Dictionary<string, string?>()) cause.Parameters[p.Key] = p.Value;
            foreach (var c in context ?? new Dictionary<string, string?>()) cause.Context[c.Key] = c.Value;
            var outer = Ambient.Value;
            Ambient.Value = cause;
            return new Scope(outer);
        }

        /// <summary>
        /// <paramref name="e"/> as written inside the current cause: its type the cause's name, its metadata the payload kind,
        /// the operation and the cause. Outside every scope it is returned as it is. The one place the wrappers stamp a cause.
        /// </summary>
        public static DomainEvent Stamp(DomainEvent e, EventPayloadKind payload, EventOperation operation, Type? entity = null)
        {
            if (e == null) throw new ArgumentNullException(nameof(e));
            var cause = Ambient.Value;
            if (cause == null) return e;
            e.EventType = cause.Name;
            e.Metadata = EventMetadata.Write(new EventMetadata { Payload = payload, Operation = operation, Cause = cause, Entity = entity?.FullName });
            return e;
        }

        private sealed class Scope : IDisposable
        {
            private readonly EventCause? _outer;
            private int _disposed;

            public Scope(EventCause? outer) => _outer = outer;

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _disposed, 1) == 0) Ambient.Value = _outer;
            }
        }
    }
}
