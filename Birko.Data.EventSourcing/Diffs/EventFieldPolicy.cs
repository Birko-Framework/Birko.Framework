using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Birko.Serialization;

namespace Birko.Data.EventSourcing.Diffs
{
    /// <summary>TASK-1083 (FEATURE-025 D9): the property never appears in an event: not in a full, diff or snapshot payload.</summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
    public sealed class EventIgnoreAttribute : Attribute
    {
    }

    /// <summary>
    /// TASK-1083 (FEATURE-025 D9): the property is recorded only as "changed", never with its value (a password hash): a diff
    /// lists it with no old or new value, and a full or snapshot payload carries it without its value.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
    public sealed class EventMaskAttribute : Attribute
    {
    }

    /// <summary>
    /// TASK-1083 (FEATURE-025 D9): which fields of an entity type are left out of its events and which are masked, from the
    /// attributes on the model and the lists given where the store is wrapped (for a model that cannot be annotated).
    /// <para>
    /// A field is named by its property path, dots between levels: <c>PasswordHash</c>, <c>Seat.Street</c>; inside a list the
    /// path names the items' property (<c>Officers.Email</c>, every officer). A listed path that names no property is refused
    /// where the store is wrapped. A cleared field reads as its type's default, so a rebuilt entity (TASK-1085) and an undo
    /// (D13) leave it at its default: that is the limit of leaving a value out of the history.
    /// </para>
    /// </summary>
    public sealed class EventFieldPolicy
    {
        private const int MaxDepth = 16;
        private readonly HashSet<string> _ignored;
        private readonly HashSet<string> _masked;

        private EventFieldPolicy(HashSet<string> ignored, HashSet<string> masked)
        {
            _ignored = ignored;
            _masked = masked;
        }

        /// <summary>No field left out or masked.</summary>
        public static readonly EventFieldPolicy None = new(new HashSet<string>(StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal));

        /// <summary>The ignored paths.</summary>
        public IReadOnlyCollection<string> Ignored => _ignored;

        /// <summary>The masked paths.</summary>
        public IReadOnlyCollection<string> Masked => _masked;

        /// <summary>Whether this policy changes anything.</summary>
        public bool IsEmpty => _ignored.Count == 0 && _masked.Count == 0;

        /// <summary>
        /// The policy of <paramref name="type"/>: its <see cref="EventIgnoreAttribute"/> and <see cref="EventMaskAttribute"/>
        /// properties at any depth, plus <paramref name="ignore"/> and <paramref name="mask"/>.
        /// </summary>
        /// <exception cref="ArgumentException">A listed path names no property, or a path is both ignored and masked.</exception>
        public static EventFieldPolicy For(Type type, IEnumerable<string>? ignore = null, IEnumerable<string>? mask = null)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            var ignored = new HashSet<string>(StringComparer.Ordinal);
            var masked = new HashSet<string>(StringComparer.Ordinal);
            Collect(type, "", ignored, masked, 0, new HashSet<Type>());
            foreach (var path in ignore ?? Enumerable.Empty<string>()) { Resolve(type, path); ignored.Add(path); }
            foreach (var path in mask ?? Enumerable.Empty<string>()) { Resolve(type, path); masked.Add(path); }
            var both = ignored.Intersect(masked).FirstOrDefault();
            if (both != null)
                throw new ArgumentException($"The field '{both}' of {type.Name} is both ignored and masked in events; choose one. (TASK-1083)");
            return ignored.Count == 0 && masked.Count == 0 ? None : new EventFieldPolicy(ignored, masked);
        }

        /// <summary>Whether the field at <paramref name="path"/> (dotted, list keys left out) never appears in an event.</summary>
        public bool IsIgnored(string path) => _ignored.Contains(path);

        /// <summary>Whether the field at <paramref name="path"/> is recorded only as changed.</summary>
        public bool IsMasked(string path) => _masked.Contains(path);

        /// <summary>
        /// A copy of <paramref name="entity"/> (through <paramref name="serializer"/>) with every ignored and masked field at
        /// its default: what a full or snapshot payload is written from. <paramref name="entity"/> is unchanged.
        /// </summary>
        public T Redact<T>(T entity, ISerializer serializer) where T : class
        {
            if (entity == null) throw new ArgumentNullException(nameof(entity));
            if (IsEmpty) return entity;
            var copy = (T)serializer.Deserialize(serializer.Serialize(entity), entity.GetType())!;
            foreach (var path in _ignored.Concat(_masked)) Clear(copy, path.Split('.'), 0);
            return copy;
        }

        /// <summary>
        /// <paramref name="value"/>, the field at <paramref name="path"/>, as a diff may carry it whole (a nested object set
        /// whole, a list recorded whole, an added or removed item): a copy with the ignored and masked fields beneath it at
        /// their default, or the value itself when none lies beneath it.
        /// </summary>
        public object? RedactValue(object? value, string path, ISerializer serializer)
        {
            if (value == null || IsEmpty) return value;
            var prefix = path + ".";
            var beneath = _ignored.Concat(_masked).Where(p => p.StartsWith(prefix, StringComparison.Ordinal)).ToList();
            if (beneath.Count == 0) return value;
            var copy = serializer.Deserialize(serializer.Serialize(value), value.GetType());
            foreach (var p in beneath) Clear(copy, p.Substring(prefix.Length).Split('.'), 0);
            return copy;
        }

        /// <summary>
        /// TASK-1163: copies the ignored and masked fields of <paramref name="source"/> onto <paramref name="target"/>, where
        /// that is unambiguous: a field on the entity or in a nested object. A field inside a list cannot be matched to the
        /// right item, so it is left as <paramref name="target"/> has it; those paths are returned.
        /// </summary>
        public IReadOnlyList<string> CopyFields(object source, object target)
        {
            var notCopied = new List<string>();
            foreach (var path in _ignored.Concat(_masked))
                if (!Copy(source, target, path.Split('.'), 0)) notCopied.Add(path);
            return notCopied;
        }

        private static bool Copy(object? source, object? target, string[] path, int at)
        {
            if (source == null || target == null) return true; // nothing there on one side: nothing to carry
            if (source is IEnumerable and not string || target is IEnumerable and not string) return false;
            var property = target.GetType().GetProperty(path[at], BindingFlags.Public | BindingFlags.Instance);
            if (property == null || !property.CanRead) return true;
            if (at == path.Length - 1)
            {
                if (property.CanWrite) property.SetValue(target, property.GetValue(source));
                return true;
            }
            return Copy(property.GetValue(source), property.GetValue(target), path, at + 1);
        }

        private static void Clear(object? target, string[] path, int at)
        {
            if (target == null) return;
            if (target is IEnumerable items and not string)
            {
                foreach (var item in items) Clear(item, path, at);
                return;
            }
            var property = target.GetType().GetProperty(path[at], BindingFlags.Public | BindingFlags.Instance);
            if (property == null) return;
            if (at == path.Length - 1)
            {
                if (property.CanWrite) property.SetValue(target, property.PropertyType.IsValueType ? Activator.CreateInstance(property.PropertyType) : null);
                return;
            }
            Clear(property.GetValue(target), path, at + 1);
        }

        private static void Resolve(Type type, string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("An empty event field path. (TASK-1083)");
            var current = type;
            foreach (var segment in path.Split('.'))
            {
                current = ItemType(current);
                var property = current.GetProperty(segment, BindingFlags.Public | BindingFlags.Instance)
                    ?? throw new ArgumentException($"The event field '{path}' names no property of {type.Name} ({current.Name} has no '{segment}'). (TASK-1083)");
                current = property.PropertyType;
            }
        }

        private static void Collect(Type type, string prefix, HashSet<string> ignored, HashSet<string> masked, int depth, HashSet<Type> seen)
        {
            type = ItemType(type);
            if (depth > MaxDepth || IsLeaf(type) || !seen.Add(type)) return;
            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (property.GetIndexParameters().Length > 0) continue;
                var path = prefix + property.Name;
                if (property.GetCustomAttribute<EventIgnoreAttribute>() != null) ignored.Add(path);
                else if (property.GetCustomAttribute<EventMaskAttribute>() != null) masked.Add(path);
                else Collect(property.PropertyType, path + ".", ignored, masked, depth + 1, seen);
            }
            seen.Remove(type);
        }

        private static Type ItemType(Type type)
        {
            if (type == typeof(string) || type == typeof(byte[])) return type;
            if (type.IsArray) return type.GetElementType()!;
            var enumerable = type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IEnumerable<>)
                ? type
                : type.GetInterfaces().FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>));
            return enumerable == null || typeof(IDictionary).IsAssignableFrom(type) ? type : enumerable.GetGenericArguments()[0];
        }

        private static bool IsLeaf(Type type)
        {
            var t = Nullable.GetUnderlyingType(type) ?? type;
            return t.IsPrimitive || t.IsEnum || t.IsValueType || t == typeof(string) || t == typeof(object) || typeof(IDictionary).IsAssignableFrom(t);
        }
    }
}
