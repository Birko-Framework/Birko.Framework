using System;
using System.Linq;
using System.Reflection;

namespace Birko.Rules;

/// <summary>
/// TASK-181, SH-L330: resolves a rule field's path segment to a property, case-insensitively. <c>Type.GetProperty</c> with
/// <c>IgnoreCase</c> threw <see cref="AmbiguousMatchException"/> when a derived model hid a base property with <c>new</c>, or
/// when two properties differed only in case. The exact-case name wins over other casings, and the most derived declaration
/// wins over the ones it hides; two candidates that neither rule separates are refused by name.
/// </summary>
internal static class RuleProperty
{
    internal static PropertyInfo? Find(Type type, string name)
    {
        var candidates = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.GetIndexParameters().Length == 0 && string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (candidates.Count <= 1) return candidates.FirstOrDefault();

        var exact = candidates.Where(p => p.Name == name).ToList();
        if (exact.Count > 0) candidates = exact;
        if (candidates.Count == 1) return candidates[0];

        var ordered = candidates.OrderByDescending(p => Depth(p.DeclaringType)).ToList();
        if (Depth(ordered[0].DeclaringType) > Depth(ordered[1].DeclaringType)) return ordered[0];
        throw new InvalidOperationException(
            $"Rule field '{name}' matches more than one property of {type.Name}: {string.Join(", ", candidates.Select(p => p.DeclaringType?.Name + "." + p.Name))}. Name it in its exact case.");
    }

    private static int Depth(Type? type)
    {
        var depth = 0;
        for (var t = type; t is not null; t = t.BaseType) depth++;
        return depth;
    }
}
