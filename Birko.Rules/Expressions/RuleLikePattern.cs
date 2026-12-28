using System.Collections.Generic;
using System;

namespace Birko.Rules;

/// <summary>
/// TASK-882 / TASK-915 — a <see cref="ComparisonOperator.Like"/> rule's pattern, as every runner of a rule reads it: <c>%</c> is
/// "any run of characters" wherever it stands, everything else is literal (<c>_</c> included), compared with
/// <see cref="StringComparison.OrdinalIgnoreCase"/> as the other string operators are. The one parser and the one matcher for
/// <see cref="RuleEvaluator"/>, <see cref="RuleExpressionConverter"/>, the SQL rule converter and the stores' translations.
/// </summary>
/// <remarks>
/// <para>
/// TASK-915 (the user's decision, 2026-12-28): an interior <c>%</c> (<c>a%b</c>) is supported. It was refused by name on
/// every runner (TASK-882) because the compiled rule had no store-translatable form; it now compiles to
/// <see cref="Matches(string?, string)"/>, which a store translates (SQL: the provider's exact pattern match) or refuses
/// by name. A pattern with at most one literal run and <c>%</c> only at its ends keeps compiling to
/// <c>Contains</c> / <c>StartsWith</c> / <c>EndsWith</c> / <c>Equals</c>.
/// </para>
/// <para>
/// Before TASK-882 the SQL rule parsed the pattern itself: <c>a%%</c> became a prefix search for the literal <c>a%</c>, where
/// the in-memory runners read the prefix <c>a</c>. Consecutive <c>%</c> are one run.
/// </para>
/// </remarks>
public readonly struct RuleLikePattern
{
    private RuleLikePattern(bool anyPrefix, bool anySuffix, IReadOnlyList<string> segments, string text)
    {
        AnyPrefix = anyPrefix;
        AnySuffix = anySuffix;
        Segments = segments;
        Text = text;
    }

    /// <summary>The pattern starts with <c>%</c>: anything may come before the first segment.</summary>
    public bool AnyPrefix { get; }

    /// <summary>The pattern ends with <c>%</c>: anything may come after the last segment.</summary>
    public bool AnySuffix { get; }

    /// <summary>The literal runs between the <c>%</c>s, in order (none for a pattern of only <c>%</c>).</summary>
    public IReadOnlyList<string> Segments { get; }

    /// <summary>The pattern as written.</summary>
    public string Text { get; }

    /// <summary>At most one literal run: it compiles to a single string method (<see cref="Core"/>).</summary>
    public bool IsSimple => Segments.Count <= 1;

    /// <summary>The one literal run of a <see cref="IsSimple"/> pattern (empty for a pattern of only <c>%</c>).</summary>
    public string Core => Segments.Count == 0 ? string.Empty : Segments[0];

    /// <summary>
    /// The pattern of a <c>Like</c> rule's <paramref name="value"/>, or null when there is none (a null or empty value): no
    /// predicate, so the rule matches nothing, negated or not (TASK-116).
    /// </summary>
    /// <param name="field">The rule's field (kept for the callers' signature; nothing is refused since TASK-915).</param>
    public static RuleLikePattern? Parse(object? value, string field)
    {
        var pattern = value?.ToString();
        if (string.IsNullOrEmpty(pattern))
            return null;
        var segments = pattern.Split('%', StringSplitOptions.RemoveEmptyEntries);
        return new RuleLikePattern(pattern.StartsWith('%'), pattern.EndsWith('%'), segments, pattern);
    }

    /// <summary>Whether <paramref name="value"/> matches, ignoring case ordinally. A null value never matches.</summary>
    public bool IsMatch(string? value) => IsMatch(value, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Whether <paramref name="value"/> matches under <paramref name="comparison"/>: the segments in order, without overlap, the
    /// first at the start unless <see cref="AnyPrefix"/>, the last at the end unless <see cref="AnySuffix"/>. Leftmost
    /// placement is enough: a later placement of a middle segment only leaves less room for the rest.
    /// </summary>
    public bool IsMatch(string? value, StringComparison comparison)
    {
        if (value is null)
            return false;
        if (Segments.Count == 0)
            return true;   // only '%': any value
        var position = 0;
        for (var i = 0; i < Segments.Count; i++)
        {
            var segment = Segments[i];
            var first = i == 0;
            var last = i == Segments.Count - 1;
            if (last && !AnySuffix)
            {
                var start = value.Length - segment.Length;
                if (start < position || !value.AsSpan(start).Equals(segment, comparison))
                    return false;
                if (first && !AnyPrefix && start != 0)
                    return false;
                return true;
            }
            if (first && !AnyPrefix)
            {
                if (!value.StartsWith(segment, comparison))
                    return false;
                position = segment.Length;
                continue;
            }
            var found = value.IndexOf(segment, position, comparison);
            if (found < 0)
                return false;
            position = found + segment.Length;
        }
        return true;
    }

    /// <summary>
    /// TASK-915: whether <paramref name="value"/> matches the <c>Like</c> <paramref name="pattern"/>, ignoring case ordinally.
    /// The compiled form of a rule <c>Like</c> with more than one literal run: in memory it runs as written; a store's translator
    /// recognises the call (SQL: the provider's exact pattern match) or refuses it by name.
    /// </summary>
    public static bool Matches(string? value, string pattern)
        => Parse(pattern, string.Empty) is { } parsed && parsed.IsMatch(value);
}
