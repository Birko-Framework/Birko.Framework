using System;
using System.Collections.Generic;
using System.Linq;

namespace Birko.Data.EventSourcing.Diffs
{
    /// <summary>
    /// TASK-1081 (FEATURE-025 D6): marks the property that identifies an item of a list, so a list of such items is diffed
    /// item by item (added, removed, changed field by field) rather than recorded whole. An item with a <c>Guid</c> property
    /// (every <c>AbstractModel</c>) needs no marker.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
    public sealed class DiffKeyAttribute : Attribute
    {
    }

    /// <summary>
    /// TASK-1081 (FEATURE-025 D6): marks a list whose order matters. Such a list is recorded whole when it changes. An
    /// unmarked list of plain values is a set of values (added, removed; a reorder alone is no change).
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
    public sealed class DiffOrderedAttribute : Attribute
    {
    }

    /// <summary>TASK-1081: what one <see cref="FieldChange"/> records.</summary>
    public enum FieldChangeKind
    {
        /// <summary>A value replaced: a scalar, a nested object that appeared or disappeared, or a list recorded whole.</summary>
        Set,
        /// <summary>An item with an identity added to a list, at <see cref="FieldChange.Index"/> of the new list.</summary>
        ItemAdded,
        /// <summary>An item with an identity removed from a list.</summary>
        ItemRemoved,
        /// <summary>The items with an identity that stayed are in another order: old and new key order.</summary>
        ItemsReordered,
        /// <summary>A plain value added to a list (a set of values), at <see cref="FieldChange.Index"/> of the new list.</summary>
        ValueAdded,
        /// <summary>A plain value removed from a list (one occurrence).</summary>
        ValueRemoved,
    }

    /// <summary>
    /// TASK-1081 (FEATURE-025 D6): one change between two states of an entity. <see cref="Path"/> leads from the entity to
    /// the changed member: property names, and <c>[key]</c> for an item of a list matched by its identity (a segment that
    /// starts with <c>[</c> is a key: no property name can). The old value travels with the new one, so the change can be
    /// undone (D13).
    /// </summary>
    public sealed class FieldChange
    {
        public List<string> Path { get; set; } = new();
        public FieldChangeKind Kind { get; set; }
        public object? OldValue { get; set; }
        public object? NewValue { get; set; }
        /// <summary>The item's identity, for <see cref="FieldChangeKind.ItemAdded"/> and <see cref="FieldChangeKind.ItemRemoved"/>.</summary>
        public string? Key { get; set; }
        /// <summary>Where an added item or value stands in the new list.</summary>
        public int? Index { get; set; }
        /// <summary>
        /// TASK-1083 (D9): the field is masked: it changed, and neither value is recorded. Applying it changes nothing, so a
        /// rebuilt entity keeps the field's default.
        /// </summary>
        public bool Masked { get; set; }

        /// <summary>The path as one string, for people: <c>Lines[3f2a…].Quantity</c>.</summary>
        public override string ToString()
            => string.Concat(Path.Select((s, i) => i == 0 || s.StartsWith("[", StringComparison.Ordinal) ? s : "." + s)) + " " + Kind;
    }

    /// <summary>
    /// TASK-1081 (FEATURE-025 D6, D4): the changes between two states of an entity, made by <see cref="EntityDiffer"/>.
    /// Empty when nothing real changed: the bookkeeping fields (<c>Version</c>, <c>CreatedAt</c>, <c>UpdatedAt</c>,
    /// <c>PrevUpdatedAt</c>) never count. Serializable through the framework serializer.
    /// </summary>
    public sealed class EntityDiff
    {
        public List<FieldChange> Changes { get; set; } = new();

        /// <summary>Nothing real changed.</summary>
        public bool IsEmpty => Changes.Count == 0;
    }
}
