using System.Collections.Generic;

namespace Birko.Data.EventSourcing.Stores
{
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
    }
}
