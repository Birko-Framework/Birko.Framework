using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Birko.Data.EventSourcing.Diffs
{
    /// <summary>
    /// TASK-1165 (FEATURE-025 D13): what undoing one update of a cause does to a record, worked out without touching storage.
    /// The update's changes are the diff between the record's states just before and just after it. A change is put back
    /// unless the record has changed at or around the same place since (the diff from the state just after it to the record
    /// as it is now): then it is left as it is and reported as a conflict. A masked change cannot be put back: its values were
    /// never recorded. Each step plans against the result of the previous one, so a cause's updates are undone newest first.
    /// </summary>
    public static class CauseUndoPlanner
    {
        /// <summary>
        /// Plans undoing the update that took the record from <paramref name="before"/> to <paramref name="after"/>, given the
        /// record as it now stands (<paramref name="current"/>, unchanged). Returns the record with every change that can be
        /// undone undone, the conflicts, and the masked paths.
        /// </summary>
        public static (T State, IReadOnlyList<UndoConflict> Conflicts, IReadOnlyList<string> Masked, int Undone) Plan<T>(
            EntityDiffer differ, EventFieldPolicy fields, Guid aggregateId, T before, T after, T current) where T : class
        {
            if (differ == null) throw new ArgumentNullException(nameof(differ));
            var made = differ.Compute(before, after, fields);
            var since = differ.Compute(after, current, fields).Changes.Select(c => (Change: c, Path: Effective(c))).ToList();
            var inverse = new EntityDiff();
            var conflicts = new List<UndoConflict>();
            var masked = new List<string>();
            foreach (var change in made.Changes)
            {
                var path = Effective(change);
                if (change.Masked) { masked.Add(Describe(path)); continue; }
                var later = since.FirstOrDefault(s => Overlaps(s.Path, path));
                if (later.Change != null)
                {
                    conflicts.Add(new UndoConflict
                    {
                        AggregateGuid = aggregateId, Path = Describe(path),
                        Written = change.NewValue ?? change.OldValue, Current = later.Change.Masked ? null : later.Change.NewValue ?? later.Change.OldValue,
                    });
                    continue;
                }
                inverse.Changes.Add(Invert(change));
            }
            return (inverse.IsEmpty ? current : differ.Apply(current, inverse), conflicts, masked, inverse.Changes.Count);
        }

        private static FieldChange Invert(FieldChange c) => c.Kind switch
        {
            FieldChangeKind.Set => new FieldChange { Path = c.Path, Kind = FieldChangeKind.Set, OldValue = c.NewValue, NewValue = c.OldValue },
            FieldChangeKind.ItemAdded => new FieldChange { Path = c.Path, Kind = FieldChangeKind.ItemRemoved, Key = c.Key, OldValue = c.NewValue },
            // The removed item's old place is not recorded: it comes back at the end of the list.
            FieldChangeKind.ItemRemoved => new FieldChange { Path = c.Path, Kind = FieldChangeKind.ItemAdded, Key = c.Key, NewValue = c.OldValue },
            FieldChangeKind.ItemsReordered => new FieldChange { Path = c.Path, Kind = FieldChangeKind.ItemsReordered, OldValue = c.NewValue, NewValue = c.OldValue },
            FieldChangeKind.ValueAdded => new FieldChange { Path = c.Path, Kind = FieldChangeKind.ValueRemoved, OldValue = c.NewValue },
            FieldChangeKind.ValueRemoved => new FieldChange { Path = c.Path, Kind = FieldChangeKind.ValueAdded, NewValue = c.OldValue },
            _ => throw new InvalidOperationException($"No inverse for {c.Kind}. (TASK-1165)"),
        };

        /// <summary>The change's place: its path, then the item's key or the plain value it adds or removes.</summary>
        private static List<string> Effective(FieldChange c)
        {
            var path = new List<string>(c.Path);
            if (c.Key != null) path.Add("[" + c.Key + "]");
            else if (c.Kind is FieldChangeKind.ValueAdded or FieldChangeKind.ValueRemoved)
                path.Add("=" + Convert.ToString(c.NewValue ?? c.OldValue, CultureInfo.InvariantCulture));
            return path;
        }

        /// <summary>The same place, or one inside the other (a whole list replaced and one of its items, say).</summary>
        private static bool Overlaps(List<string> a, List<string> b)
        {
            var n = Math.Min(a.Count, b.Count);
            for (var i = 0; i < n; i++) if (!string.Equals(a[i], b[i], StringComparison.Ordinal)) return false;
            return true;
        }

        private static string Describe(List<string> path)
            => string.Concat(path.Select((s, i) => i == 0 || s.StartsWith("[", StringComparison.Ordinal) || s.StartsWith("=", StringComparison.Ordinal) ? s : "." + s));
    }

    /// <summary>TASK-1165: a change a cause made that was left as it is, because the record changed there since.</summary>
    public sealed class UndoConflict
    {
        public Guid AggregateGuid { get; init; }
        /// <summary>Where: <c>Name</c>, <c>Officers[3f2a…].Role</c>.</summary>
        public string Path { get; init; } = string.Empty;
        /// <summary>The value the cause wrote there.</summary>
        public object? Written { get; init; }
        /// <summary>The value there now (null when masked).</summary>
        public object? Current { get; init; }
        /// <summary>
        /// TASK-1166: for a whole record (an empty <see cref="Path"/>), why it was left: "created by the cause, and changed
        /// since", or "deleted by the cause, and present again since". Null for a field.
        /// </summary>
        public string? Reason { get; init; }
    }
}
