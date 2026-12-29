using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Birko.Serialization;
using Birko.Serialization.Json;

namespace Birko.Data.EventSourcing.Diffs
{
    /// <summary>
    /// TASK-1081 (FEATURE-025 D6, D4): the deep diff between two states of an entity, and applying one. One producer for
    /// the store wrappers' change mode (TASK-1084) and rebuilding from changes (TASK-1085).
    /// <para>
    /// <see cref="Compute{T}"/> lists each changed field with its old and new value. A nested object is followed field by
    /// field (a path per field); one that appears or disappears is set whole. A list of items with an identity (a
    /// <see cref="DiffKeyAttribute"/> property, else a <c>Guid</c>) is matched by it: an item added, removed or changed field
    /// by field, and a reorder of the items that stayed. A list of plain values is a set of values: values added and removed,
    /// a reorder alone being no change; marked <see cref="DiffOrderedAttribute"/> it is recorded whole. A list of objects
    /// with no identity (or whose items are not all keyed, or keyed twice) is recorded whole, and so is a dictionary. The
    /// bookkeeping fields never count, at any depth (D4).
    /// </para>
    /// <para>
    /// <see cref="Apply{T}"/> applies a diff to a copy of a state: <c>Apply(before, Compute(before, after))</c> equals
    /// <c>after</c> (a list of plain values up to its order, since its order is not recorded). Values may arrive as the
    /// serializer's own form after a round trip (a <c>JsonElement</c>); they are converted to the member's type through the
    /// same serializer.
    /// </para>
    /// </summary>
    public sealed class EntityDiffer
    {
        /// <summary>The bookkeeping fields that change on every save and never count as a change (D4).</summary>
        public static readonly IReadOnlyCollection<string> BookkeepingFields = new[] { "Version", "CreatedAt", "UpdatedAt", "PrevUpdatedAt" };

        private const int MaxDepth = 64;
        private static readonly ConcurrentDictionary<Type, PropertyInfo[]> PropertiesByType = new();
        private readonly ISerializer _serializer;

        public EntityDiffer(ISerializer? serializer = null) => _serializer = serializer ?? new SystemJsonSerializer();

        // ── Compute ──

        /// <summary>The changes that turn <paramref name="before"/> into <paramref name="after"/>; empty when none is real.</summary>
        public EntityDiff Compute<T>(T before, T after) where T : class => Compute(before, after, EventFieldPolicy.None);

        /// <summary>
        /// TASK-1083 (D9): as <see cref="Compute{T}(T, T)"/>, leaving out the fields <paramref name="policy"/> ignores and
        /// recording those it masks as changed with no value. Whole values the diff carries (an object set whole, a list
        /// recorded whole, an added or removed item) are copies with those fields at their default.
        /// </summary>
        public EntityDiff Compute<T>(T before, T after, EventFieldPolicy policy) where T : class
        {
            if (before == null) throw new ArgumentNullException(nameof(before));
            if (after == null) throw new ArgumentNullException(nameof(after));
            if (policy == null) throw new ArgumentNullException(nameof(policy));
            var diff = new EntityDiff();
            DiffObject(typeof(T), before, after, new List<string>(), diff.Changes, 0, policy);
            return diff;
        }

        /// <summary>The policy's name for a path: its property names, dotted, list keys left out.</summary>
        private static string PolicyPath(List<string> path) => string.Join(".", path.Where(s => !IsKeySegment(s)));

        private void DiffObject(Type type, object a, object b, List<string> path, List<FieldChange> changes, int depth, EventFieldPolicy policy)
        {
            if (depth > MaxDepth)
                throw new InvalidOperationException($"The diff of {type.Name} is deeper than {MaxDepth} levels at {string.Join(".", path)}: a cycle? (TASK-1081)");
            foreach (var property in Properties(type))
            {
                var at = new List<string>(path) { property.Name };
                var named = PolicyPath(at);
                if (policy.IsIgnored(named)) continue;
                var va = property.GetValue(a);
                var vb = property.GetValue(b);
                if (policy.IsMasked(named))
                {
                    if (!ScalarEquals(va, vb) && !SameJson(va, vb)) changes.Add(new FieldChange { Path = at, Kind = FieldChangeKind.Set, Masked = true });
                    continue;
                }
                DiffValue(property.PropertyType, property, va, vb, at, changes, depth + 1, policy);
            }
        }

        private void DiffValue(Type type, PropertyInfo property, object? a, object? b, List<string> path, List<FieldChange> changes, int depth, EventFieldPolicy policy)
        {
            switch (Classify(type))
            {
                case Shape.Scalar:
                    if (!ScalarEquals(a, b)) changes.Add(Set(path, a, b, policy));
                    return;
                case Shape.Whole:
                    if (!SameJson(a, b)) changes.Add(Set(path, a, b, policy));
                    return;
                case Shape.Object:
                    if (a == null && b == null) return;
                    if (a == null || b == null) { changes.Add(Set(path, a, b, policy)); return; }
                    DiffObject(type, a, b, path, changes, depth, policy);
                    return;
                case Shape.List:
                    DiffList(ElementType(type)!, property, a as IEnumerable, b as IEnumerable, path, changes, depth, policy);
                    return;
            }
        }

        private void DiffList(Type element, PropertyInfo property, IEnumerable? a, IEnumerable? b, List<string> path, List<FieldChange> changes, int depth, EventFieldPolicy policy)
        {
            if (a == null || b == null)
            {
                if (!SameJson(a, b)) changes.Add(Set(path, a, b, policy));
                return;
            }
            var before = a.Cast<object?>().ToList();
            var after = b.Cast<object?>().ToList();
            var shape = Classify(element);

            if (property.GetCustomAttribute<DiffOrderedAttribute>() != null || shape == Shape.List || shape == Shape.Whole)
            {
                if (!SameJson(before, after)) changes.Add(Set(path, a, b, policy));
                return;
            }

            if (shape == Shape.Scalar)
            {
                // A set of values: each occurrence removed, then each added at its place in the new list.
                var remaining = new List<object?>(after);
                foreach (var value in before)
                {
                    var match = remaining.FindIndex(v => ScalarEquals(v, value));
                    if (match >= 0) remaining.RemoveAt(match);
                    else changes.Add(new FieldChange { Path = path, Kind = FieldChangeKind.ValueRemoved, OldValue = value });
                }
                var left = new List<object?>(before);
                for (var i = 0; i < after.Count; i++)
                {
                    var match = left.FindIndex(v => ScalarEquals(v, after[i]));
                    if (match >= 0) left.RemoveAt(match);
                    else changes.Add(new FieldChange { Path = path, Kind = FieldChangeKind.ValueAdded, NewValue = after[i], Index = i });
                }
                return;
            }

            // Objects: matched by identity when every item has a distinct one, else recorded whole.
            var key = KeyProperty(element);
            var beforeKeys = key == null ? null : Keys(before, key);
            var afterKeys = key == null ? null : Keys(after, key);
            if (beforeKeys == null || afterKeys == null)
            {
                if (!SameJson(before, after)) changes.Add(Set(path, a, b, policy));
                return;
            }

            var afterSet = new HashSet<string>(afterKeys, StringComparer.Ordinal);
            var beforeSet = new HashSet<string>(beforeKeys, StringComparer.Ordinal);
            for (var i = 0; i < before.Count; i++)
                if (!afterSet.Contains(beforeKeys[i]))
                    changes.Add(new FieldChange { Path = path, Kind = FieldChangeKind.ItemRemoved, Key = beforeKeys[i], OldValue = policy.RedactValue(before[i], PolicyPath(path), _serializer) });

            var keptBefore = beforeKeys.Where(afterSet.Contains).ToList();
            var keptAfter = afterKeys.Where(beforeSet.Contains).ToList();
            if (!keptBefore.SequenceEqual(keptAfter, StringComparer.Ordinal))
                changes.Add(new FieldChange { Path = path, Kind = FieldChangeKind.ItemsReordered, OldValue = keptBefore, NewValue = keptAfter });

            for (var i = 0; i < after.Count; i++)
                if (!beforeSet.Contains(afterKeys[i]))
                    changes.Add(new FieldChange { Path = path, Kind = FieldChangeKind.ItemAdded, Key = afterKeys[i], NewValue = policy.RedactValue(after[i], PolicyPath(path), _serializer), Index = i });

            var beforeByKey = new Dictionary<string, object>(StringComparer.Ordinal);
            for (var i = 0; i < before.Count; i++) beforeByKey[beforeKeys[i]] = before[i]!;
            for (var i = 0; i < after.Count; i++)
                if (beforeByKey.TryGetValue(afterKeys[i], out var old))
                    DiffObject(element, old, after[i]!, new List<string>(path) { "[" + afterKeys[i] + "]" }, changes, depth + 1, policy);
        }

        private FieldChange Set(List<string> path, object? a, object? b, EventFieldPolicy policy) => new()
        {
            Path = path,
            Kind = FieldChangeKind.Set,
            OldValue = policy.RedactValue(a, PolicyPath(path), _serializer),
            NewValue = policy.RedactValue(b, PolicyPath(path), _serializer),
        };

        /// <summary>Each item's identity as text, or null when an item is null, has none, or two share one.</summary>
        private static List<string>? Keys(List<object?> items, PropertyInfo key)
        {
            var keys = new List<string>(items.Count);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in items)
            {
                if (item == null) return null;
                var value = key.GetValue(item);
                if (value == null || (value is Guid g && g == Guid.Empty)) return null;
                var text = Convert.ToString(value, CultureInfo.InvariantCulture)!;
                if (!seen.Add(text)) return null;
                keys.Add(text);
            }
            return keys;
        }

        // ── Apply ──

        /// <summary>A copy of <paramref name="state"/> with <paramref name="diff"/> applied; <paramref name="state"/> is unchanged.</summary>
        public T Apply<T>(T state, EntityDiff diff) where T : class
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (diff == null) throw new ArgumentNullException(nameof(diff));
            var copy = (T)_serializer.Deserialize(_serializer.Serialize(state), typeof(T))!;
            foreach (var change in diff.Changes) ApplyChange(typeof(T), copy, change);
            return copy;
        }

        private void ApplyChange(Type rootType, object root, FieldChange change)
        {
            if (change.Path.Count == 0) throw new InvalidOperationException("A change with no path. (TASK-1081)");
            if (change.Masked) return; // TASK-1083: its value was never recorded, so the field keeps what it has
            // Walk to the object that holds the last member.
            object current = root;
            var type = rootType;
            for (var i = 0; i < change.Path.Count - 1; i++)
            {
                var segment = change.Path[i];
                if (IsKeySegment(segment)) continue; // consumed with the list property before it
                var property = Property(type, segment);
                var value = property.GetValue(current);
                if (i + 1 < change.Path.Count && IsKeySegment(change.Path[i + 1]))
                {
                    var element = ElementType(property.PropertyType)!;
                    var key = KeyProperty(element) ?? throw Missing(change, $"{element.Name} has no identity");
                    var wanted = change.Path[i + 1][1..^1];
                    value = (value as IEnumerable)?.Cast<object?>().FirstOrDefault(item => item != null
                        && Convert.ToString(key.GetValue(item), CultureInfo.InvariantCulture) == wanted)
                        ?? throw Missing(change, $"no item [{wanted}]");
                    type = element;
                }
                else
                {
                    type = property.PropertyType;
                }
                current = value ?? throw Missing(change, $"{segment} is null");
            }

            var target = Property(type, change.Path[^1]);
            if (change.Kind == FieldChangeKind.Set)
            {
                target.SetValue(current, ConvertTo(change.NewValue, target.PropertyType));
                return;
            }

            var elementType = ElementType(target.PropertyType) ?? throw Missing(change, $"{target.Name} is not a list");
            var items = ((target.GetValue(current) as IEnumerable)?.Cast<object?>() ?? Enumerable.Empty<object?>()).ToList();
            var keyProperty = KeyProperty(elementType);
            string? KeyOf(object? item) => item == null || keyProperty == null ? null : Convert.ToString(keyProperty.GetValue(item), CultureInfo.InvariantCulture);
            switch (change.Kind)
            {
                case FieldChangeKind.ItemRemoved:
                    items.RemoveAll(item => KeyOf(item) == change.Key);
                    break;
                case FieldChangeKind.ItemsReordered:
                    var order = (List<string>)ConvertTo(change.NewValue, typeof(List<string>))!;
                    var kept = items.Where(item => order.Contains(KeyOf(item)!)).OrderBy(item => order.IndexOf(KeyOf(item)!)).ToList();
                    var keptIndex = 0;
                    for (var i = 0; i < items.Count; i++)
                        if (order.Contains(KeyOf(items[i])!)) items[i] = kept[keptIndex++];
                    break;
                case FieldChangeKind.ItemAdded:
                case FieldChangeKind.ValueAdded:
                    items.Insert(Math.Min(change.Index ?? items.Count, items.Count), ConvertTo(change.NewValue, elementType));
                    break;
                case FieldChangeKind.ValueRemoved:
                    var old = ConvertTo(change.OldValue, elementType);
                    var at = items.FindIndex(v => ScalarEquals(v, old));
                    if (at >= 0) items.RemoveAt(at);
                    break;
            }
            target.SetValue(current, BuildList(target.PropertyType, elementType, items));
        }

        private static InvalidOperationException Missing(FieldChange change, string what)
            => new($"The change {change} cannot be applied: {what}. (TASK-1081)");

        private static bool IsKeySegment(string segment) => segment.StartsWith("[", StringComparison.Ordinal) && segment.EndsWith("]", StringComparison.Ordinal);

        private static object BuildList(Type listType, Type element, List<object?> items)
        {
            if (listType.IsArray)
            {
                var array = Array.CreateInstance(element, items.Count);
                for (var i = 0; i < items.Count; i++) array.SetValue(items[i], i);
                return array;
            }
            var concrete = listType.IsInterface || listType.IsAbstract ? typeof(List<>).MakeGenericType(element) : listType;
            var list = (IList)Activator.CreateInstance(concrete)!;
            foreach (var item in items) list.Add(item);
            return list;
        }

        /// <summary>A value as <paramref name="type"/>: as it is when it already is one, else through the serializer.</summary>
        private object? ConvertTo(object? value, Type type)
        {
            if (value == null) return null;
            var underlying = Nullable.GetUnderlyingType(type) ?? type;
            if (underlying.IsInstanceOfType(value)) return value;
            return _serializer.Deserialize(_serializer.Serialize(value), type);
        }

        // ── Shapes ──

        private enum Shape { Scalar, Object, List, Whole }

        private static Shape Classify(Type type)
        {
            var t = Nullable.GetUnderlyingType(type) ?? type;
            if (t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(decimal) || t == typeof(byte[]) || t.IsValueType)
                return Shape.Scalar;
            if (typeof(IDictionary).IsAssignableFrom(t) || ImplementsGeneric(t, typeof(IDictionary<,>)) || ImplementsGeneric(t, typeof(IReadOnlyDictionary<,>)))
                return Shape.Whole;
            if (ElementType(t) != null) return Shape.List;
            if (t == typeof(object)) return Shape.Whole;
            return Shape.Object;
        }

        private static Type? ElementType(Type type)
        {
            if (type == typeof(string) || type == typeof(byte[])) return null;
            if (type.IsArray) return type.GetElementType();
            var enumerable = type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IEnumerable<>)
                ? type
                : type.GetInterfaces().FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>));
            return enumerable?.GetGenericArguments()[0];
        }

        private static bool ImplementsGeneric(Type type, Type definition)
            => (type.IsGenericType && type.GetGenericTypeDefinition() == definition)
               || type.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == definition);

        private static PropertyInfo[] Properties(Type type) => PropertiesByType.GetOrAdd(type, t => t
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanRead && p.CanWrite && p.GetIndexParameters().Length == 0 && !BookkeepingFields.Contains(p.Name))
            .ToArray());

        private static PropertyInfo Property(Type type, string name)
            => type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance)
               ?? throw new InvalidOperationException($"{type.Name} has no property {name}. (TASK-1081)");

        private static PropertyInfo? KeyProperty(Type element)
        {
            var properties = element.GetProperties(BindingFlags.Public | BindingFlags.Instance);
            return properties.FirstOrDefault(p => p.GetCustomAttribute<DiffKeyAttribute>() != null)
                ?? properties.FirstOrDefault(p => p.Name == "Guid" && (p.PropertyType == typeof(Guid) || p.PropertyType == typeof(Guid?)));
        }

        private static bool ScalarEquals(object? a, object? b)
        {
            if (a is byte[] x && b is byte[] y) return x.AsSpan().SequenceEqual(y);
            return Equals(a, b);
        }

        private bool SameJson(object? a, object? b)
            => ReferenceEquals(a, b) || (a != null && b != null && _serializer.Serialize(a) == _serializer.Serialize(b));
    }
}
