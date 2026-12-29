using System.Collections.Generic;

namespace Birko.Data.EventSourcing.Stores
{
    /// <summary>TASK-1084 (FEATURE-025 D1): what a wrapped store's update events hold.</summary>
    public enum UpdatePayload
    {
        /// <summary>The whole entity, as every event before FEATURE-025: the default, byte for byte as before.</summary>
        Full,
        /// <summary>Only what changed (an <c>EntityDiff</c>), the stored entity read first to know the old values (D3).</summary>
        Diff,
    }

    /// <summary>
    /// TASK-1083 (FEATURE-025): how a wrapped store records its events, set where the store is wrapped. Grows with the
    /// feature (change mode, TASK-1084).
    /// </summary>
    public sealed class EventSourcingOptions
    {
        /// <summary>
        /// Fields left out of every event, as property paths (<c>PasswordHash</c>, <c>Seat.Street</c>, <c>Officers.Email</c>),
        /// for a model that cannot carry <see cref="Diffs.EventIgnoreAttribute"/>. A path that names no property is refused.
        /// </summary>
        public IReadOnlyCollection<string> Ignore { get; init; } = System.Array.Empty<string>();

        /// <summary>Fields recorded only as changed, never with a value (<see cref="Diffs.EventMaskAttribute"/>'s list form).</summary>
        public IReadOnlyCollection<string> Mask { get; init; } = System.Array.Empty<string>();

        /// <summary>
        /// TASK-1084 (D1, D3, D10): what an update event holds; <see cref="UpdatePayload.Full"/> by default. In
        /// <see cref="UpdatePayload.Diff"/> an update reads the stored entity first, records only what changed, and an update
        /// that changes nothing appends no event and leaves the version where it was (the entity is still saved). Create
        /// events stay full; delete events are unchanged.
        /// </summary>
        public UpdatePayload Updates { get; init; } = UpdatePayload.Full;

        /// <summary>
        /// TASK-1085 (D2): in change mode, an update whose new version is a multiple of this is written as a full snapshot
        /// instead of a diff, so rebuilding applies fewer than this many diffs. 100 by default; at least 1.
        /// </summary>
        public int SnapshotEvery { get; init; } = 100;
    }
}
