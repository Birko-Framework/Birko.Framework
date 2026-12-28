using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.Stores;
using Birko.Rules;
using FluentAssertions;
using Xunit;

namespace Birko.Tests.Shared.StoreContract;

/// <summary>
/// TASK-916 (the user's decision, 2026-12-27): a rule's string ordering is Ordinal in every engine, and compiles to
/// <c>x.Code != null &amp;&amp; string.CompareOrdinal(x.Code, value) &lt;op&gt; 0</c> (<see cref="RuleExpressionConverter"/>). A store
/// that takes the compiled rule (a <c>RuleSpecification</c>) reads exactly the rows C# selects, or refuses it by name where it
/// declares it has no Ordinal form (<see cref="RefusesOrdinalStringOrdering"/>); it never answers in its own collation.
/// The document type has the <see cref="NullOrderingScopeContract{T}"/> shape (<c>Code</c>, <c>A</c>, ...), set by name.
/// </summary>
public abstract class RuleStringOrderingContract<T> where T : AbstractModel, new()
{
    protected virtual bool Ready() => true;

    /// <summary>Makes earlier writes visible to a read (Elasticsearch refreshes); nothing by default.</summary>
    protected virtual void Settle() { }

    /// <summary>A measured gap: the store has no Ordinal string ordering and refuses the compiled rule by name. Returns the reason, or null.</summary>
    protected virtual string? RefusesOrdinalStringOrdering => null;

    protected abstract IAsyncBulkStore<T> NewAsyncStore();

    // Ordinal and the usual collations disagree on each: 'B' (66) < 'a' (97); "B " after "B"; U+0131 above ASCII.
    private static readonly string?[] Codes = { "B", "Banana", "apple", "A", "b", null, "B ", "ı", "a\nB" };

    public static TheoryData<string> Shapes() => new()
    {
        "GreaterThan B", "GreaterThanOrEqual B", "LessThan b", "LessThanOrEqual apple", "Between A..apple", "NOT GreaterThan B",
    };

    private static Rule RuleOf(string shape) => shape switch
    {
        "GreaterThan B" => new Rule("Code", ComparisonOperator.GreaterThan, "B"),
        "GreaterThanOrEqual B" => new Rule("Code", ComparisonOperator.GreaterThanOrEqual, "B"),
        "LessThan b" => new Rule("Code", ComparisonOperator.LessThan, "b"),
        "LessThanOrEqual apple" => new Rule("Code", ComparisonOperator.LessThanOrEqual, "apple"),
        "Between A..apple" => new Rule("Code", ComparisonOperator.Between, "A") { UpperValue = "apple" },
        _ => new Rule("Code", ComparisonOperator.GreaterThan, "B") { IsNegated = true },
    };

    private static List<T> Rows() => Codes.Select((code, i) =>
    {
        var row = new T();
        typeof(T).GetProperty("Code")!.SetValue(row, code);
        typeof(T).GetProperty("A")!.SetValue(row, i + 1);
        return row;
    }).ToList();

    private static List<int> As(IEnumerable<T> rows) => rows.Select(r => (int)typeof(T).GetProperty("A")!.GetValue(r)!).OrderBy(a => a).ToList();

    [Theory]
    [MemberData(nameof(Shapes))]
    public async Task A_compiled_string_ordering_rule_reads_what_CSharp_selects(string shape)
    {
        if (!Ready()) return;
        var store = NewAsyncStore();
        var rows = Rows();
        foreach (var row in rows) await store.CreateAsync(row);
        Settle();
        var filter = RuleExpressionConverter.ToExpression<T>(RuleOf(shape));
        var expected = As(rows.Where(filter.Compile()));

        Func<Task<List<int>>> read = async () => As(await store.ReadAsync(filter));

        if (RefusesOrdinalStringOrdering is { } reason)
        {
            // Inverted (rule 56): the day the store answers, this fails and the declaration is removed.
            await read.Should().ThrowAsync<NotSupportedException>(reason);
            return;
        }
        (await read()).Should().Equal(expected, $"{shape}: C#'s string.CompareOrdinal, not the store's collation");
    }

    /// <summary>TASK-915: a measured gap: the store has no exact form for an interior-'%' Like and refuses it by name; the reason, or null.</summary>
    protected virtual string? RefusesInteriorLike => null;

    /// <summary>TASK-915: the store refuses a case-insensitive string match (a simple Like) by name; the reason, or null.</summary>
    protected virtual string? RefusesCaseInsensitiveMatch => null;

    /// <summary>TASK-1159: a measured wrong answer to a case-insensitive string match (a simple Like); the reason, or null.</summary>
    protected virtual string? KnownCaseInsensitiveGap => null;

    public static TheoryData<string> LikePatterns() => new() { "b%a", "%a%n%", "A%E", "b%%", "%b% ", "a%b", "%I%", "%a%a%a%" };

    /// <summary>
    /// TASK-915 (the user's decision, 2026-12-28): a compiled rule <c>Like</c> with an interior <c>%</c>
    /// (<c>RuleLikePattern.Matches</c>) reads exactly the rows C# selects (OrdinalIgnoreCase), or is refused by name where the
    /// store declares it has no exact form (<see cref="RefusesInteriorLike"/>); never a silent other answer.
    /// </summary>
    [Theory]
    [MemberData(nameof(LikePatterns))]
    public async Task A_compiled_interior_like_rule_reads_what_CSharp_selects(string pattern)
    {
        if (!Ready()) return;
        var store = NewAsyncStore();
        var rows = Rows();
        foreach (var row in rows) await store.CreateAsync(row);
        Settle();
        var filter = RuleExpressionConverter.ToExpression<T>(new Rule("Code", ComparisonOperator.Like, pattern));
        var expected = As(rows.Where(filter.Compile()));

        Func<Task<List<int>>> read = async () => As(await store.ReadAsync(filter));

        var interior = pattern.Trim('%').Contains('%');
        var refusal = interior ? RefusesInteriorLike : RefusesCaseInsensitiveMatch;
        if (refusal is { } reason)
        {
            // Inverted (rule 56): refused by name (a NotSupportedException, or the provider's own query exception naming the
            // method); the day the store answers, the declaration goes.
            (await read.Should().ThrowAsync<Exception>(reason)).Which.Should().Match<Exception>(e => e is NotSupportedException
                || e.Message.Contains("Matches") || e.Message.Contains("OrdinalIgnoreCase"));
            return;
        }
        if (!interior && KnownCaseInsensitiveGap is { } gap)
        {
            // Inverted (rule 56): a measured wrong answer, filed as its own task; the day it is fixed this fails and the gap goes.
            (await read()).Should().NotEqual(expected, gap);
            return;
        }
        (await read()).Should().Equal(expected, $"Like {pattern}: C#'s OrdinalIgnoreCase match");
    }
}
