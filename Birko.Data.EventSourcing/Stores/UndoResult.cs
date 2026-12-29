using System;
using System.Collections.Generic;
using Birko.Data.EventSourcing.Diffs;

namespace Birko.Data.EventSourcing.Stores
{
    /// <summary>TASK-1165 (FEATURE-025 D13): what undoing a cause did.</summary>
    public sealed class UndoResult
    {
        /// <summary>The records changed by the undo, each with one new event under the undo's cause.</summary>
        public IReadOnlyList<Guid> Changed { get; init; } = new List<Guid>();

        /// <summary>TASK-1166: the records the cause created, deleted by the undo.</summary>
        public IReadOnlyList<Guid> Deleted { get; init; } = new List<Guid>();

        /// <summary>TASK-1166: the records the cause deleted, recreated by the undo from their state before the delete.</summary>
        public IReadOnlyList<Guid> Recreated { get; init; } = new List<Guid>();

        /// <summary>How many changes were put back.</summary>
        public int Undone { get; init; }

        /// <summary>Changes left as they are because the record changed there since the cause.</summary>
        public IReadOnlyList<UndoConflict> Conflicts { get; init; } = new List<UndoConflict>();

        /// <summary>
        /// Changes that cannot be put back because their values were never recorded: <c>"{record} {path}"</c> for each masked
        /// change the cause made. Ignored fields are not recorded at all, so a cause's changes to them are not known.
        /// </summary>
        public IReadOnlyList<string> NotRestorable { get; init; } = new List<string>();

        /// <summary>
        /// Records the cause wrote that this store does not hold: another entity type (named in the events' metadata), or
        /// deleted since the cause.
        /// </summary>
        public IReadOnlyList<Guid> Skipped { get; init; } = new List<Guid>();

        /// <summary>The cause the undo was recorded under, so it can itself be undone.</summary>
        public Events.EventCause? UndoCause { get; init; }
    }
}
