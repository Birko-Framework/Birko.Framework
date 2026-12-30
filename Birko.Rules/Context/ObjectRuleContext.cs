using System;
using System.Collections.Concurrent;
using System.Reflection;

namespace Birko.Rules;

/// <summary>
/// Rule context that reads property values from any object via reflection.
/// Caches property lookups per type for performance.
/// </summary>
public class ObjectRuleContext<T> : IRuleContext where T : class
{
    private static readonly ConcurrentDictionary<string, PropertyInfo[]?> PathCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly T _instance;

    public ObjectRuleContext(T instance)
    {
        _instance = instance ?? throw new ArgumentNullException(nameof(instance));
    }

    /// <summary>
    /// The value of <paramref name="field"/>, a property name or a dotted path (<c>Address.City</c>). False when the type
    /// has no such property, or when an intermediate of the path is null: there is no value to compare, which the store
    /// filter answers the same way (its null guards, TASK-144).
    /// </summary>
    public bool TryGetValue(string field, out object? value)
    {
        value = null;
        var path = GetPath(field);
        if (path is null)
            return false;

        object? current = _instance;
        for (var i = 0; i < path.Length; i++)
        {
            if (current is null)
                return false;
            current = path[i].GetValue(current);
        }
        value = current;
        return true;
    }

    public bool HasField(string field) => GetPath(field) is not null;

    /// <summary>TASK-916: the declared type of the property <paramref name="field"/> names, null when there is none.</summary>
    public Type? FieldType(string field) => GetPath(field) is { Length: > 0 } path ? path[^1].PropertyType : null;

    /// <summary>A typed entity's fields are its properties: one it does not have is a mistake in the rule.</summary>
    public bool HasFixedFields => true;

    private static PropertyInfo[]? GetPath(string field)
    {
        // TASK-188 (SH-L280): a rule with no field names no property; it used to throw an unnamed exception from the cache.
        if (string.IsNullOrWhiteSpace(field)) return null;
        // TASK-181, SH-L329: only a resolved path is cached, as RuleExpressionConverter's.
        if (PathCache.TryGetValue(field, out var cached)) return cached;
        var parts = field.Split('.');
        var path = new PropertyInfo[parts.Length];
        var current = typeof(T);
        for (var i = 0; i < parts.Length; i++)
        {
            var prop = RuleProperty.Find(current, parts[i]); // SH-L330
            if (prop is null)
                return null;
            path[i] = prop;
            current = prop.PropertyType;
        }
        return PathCache.GetOrAdd(field, path);
    }
}
