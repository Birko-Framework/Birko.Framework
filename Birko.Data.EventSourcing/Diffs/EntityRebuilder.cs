using System;
using System.Collections.Generic;
using System.Linq;
using Birko.Data.EventSourcing.Events;
using Birko.Serialization;
using Birko.Serialization.Json;

namespace Birko.Data.EventSourcing.Diffs
{
    /// <summary>
    /// TASK-1085 (FEATURE-025 D2): an entity rebuilt from the events a store wrapper wrote, the one producer of rebuilding. In
    /// version order (up to a version, when one is asked for): a full or snapshot event replaces the state, a diff event is
    /// applied to it (<see cref="EntityDiffer.Apply{T}"/>), a delete clears it. So a stream written in full mode, a stream in
    /// change mode, and a mixed one (full events before the store switched to change mode) all rebuild, and the work starts at
    /// the latest full state: at most one snapshot interval of diffs is applied.
    /// <para>
    /// Fields left out of events or masked (TASK-1083) come back at their default: the documented limit of not recording a
    /// value. A diff with no full state before it, or an event whose data is not the entity, is refused by name.
    /// </para>
    /// </summary>
    public sealed class EntityRebuilder
    {
        private readonly ISerializer _serializer;
        private readonly EntityDiffer _differ;

        public EntityRebuilder(ISerializer? serializer = null)
        {
            _serializer = serializer ?? new SystemJsonSerializer();
            _differ = new EntityDiffer(_serializer);
        }

        /// <summary>
        /// The entity as of <paramref name="toVersion"/> (the latest when null), or null when it did not exist then (no
        /// events, or deleted).
        /// </summary>
        public T? Rebuild<T>(IEnumerable<IEvent> events, long? toVersion = null) where T : Birko.Data.Models.AbstractModel
        {
            if (events == null) throw new ArgumentNullException(nameof(events));
            var ordered = events.Where(e => toVersion == null || e.Version <= toVersion).OrderBy(e => e.Version).ToList();
            var read = ordered.Select(e => (Event: e, Metadata: EventMetadata.Read(e))).ToList();

            // Start at the latest full state: the events before it cannot change the result.
            var start = read.FindLastIndex(r => r.Metadata.Payload != EventPayloadKind.Diff);
            if (start < 0 && read.Count > 0)
                throw Refused(read[0].Event, "the stream starts with a diff: there is no full state to apply it to");

            T? state = null;
            for (var i = Math.Max(start, 0); i < read.Count; i++)
            {
                var (e, metadata) = read[i];
                if (metadata.Operation == EventOperation.Deleted) { state = null; continue; }
                if (metadata.Payload == EventPayloadKind.Diff)
                {
                    if (state == null) throw Refused(e, "a diff with no full state before it (the entity was deleted or never created)");
                    var diff = _serializer.Deserialize<EntityDiff>(e.EventData) ?? throw Refused(e, "its data is not a diff");
                    state = _differ.Apply(state, diff);
                }
                else
                {
                    try { state = _serializer.Deserialize<T>(e.EventData) ?? throw Refused(e, "its data is empty"); }
                    catch (Exception ex) when (ex is not InvalidOperationException) { throw Refused(e, $"its data is not a {typeof(T).Name} ({ex.Message})"); }
                }
                if (state is Birko.Data.EventSourcing.Models.IEventSourced sourced) sourced.Version = e.Version;
                else SetVersion(state, e.Version);
            }
            return state;
        }

        /// <summary>The entity's <c>Version</c>, when it has one (every <c>IEventSourced</c>), is the event's.</summary>
        private static void SetVersion(object? state, long version)
        {
            var property = state?.GetType().GetProperty("Version");
            if (property != null && property.CanWrite && property.PropertyType == typeof(long)) property.SetValue(state, version);
        }

        private static InvalidOperationException Refused(IEvent e, string why)
            => new($"Event {e.Version} of aggregate {e.AggregateGuid} cannot be rebuilt from: {why}. (TASK-1085)");
    }
}
