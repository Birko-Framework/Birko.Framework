using System.Collections.Generic;

namespace Birko.Data.EventSourcing.Stores
{
    /// <summary>TASK-1163 (FEATURE-025 D13): what restoring a record to an earlier version did.</summary>
    public sealed class RestoreResult
    {
        /// <summary>Whether a change was written: false when the record already had that version's state.</summary>
        public bool Changed { get; init; }

        /// <summary>The version restored from.</summary>
        public long FromVersion { get; init; }

        /// <summary>
        /// Fields that could not be restored: left out of events or masked (D9), so their earlier value was never recorded.
        /// Those on the record or in a nested object keep their current value; those inside a list are at their default.
        /// </summary>
        public IReadOnlyList<string> NotRestored { get; init; } = new List<string>();
    }
}
