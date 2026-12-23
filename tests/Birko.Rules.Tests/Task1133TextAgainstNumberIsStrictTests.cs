using System.Collections.Generic;
using Birko.Rules;
using FluentAssertions;
using Xunit;

namespace Birko.Rules.Tests;

/// <summary>
/// TASK-1133 (the user's decision, 2026-12-23: strict, by the field's type). A rule's value is converted to the field's type
/// exactly, and a text field compares the value's invariant text exactly; text is never read as a number. Measured before:
/// a text field "5.0" against the number 5 matched in the in-memory engine (it parsed the field) and not in the store filter
/// (it compared text), so the two engines disagreed on the same rule and the same row. Each case runs both engines.
/// </summary>
public class Task1133TextAgainstNumberIsStrictTests
{
    public sealed class Item
    {
        public int Qty { get; set; }
        public decimal Price { get; set; }
        public string Code { get; set; } = "";
    }

    private static (bool Evaluator, bool Store) Both(Item item, Rule rule)
        => (new RuleEvaluator().Evaluate(rule, new ObjectRuleContext<Item>(item)).IsMatch,
            RuleExpressionConverter.ToExpression<Item>(rule)!.Compile()(item));

    public static IEnumerable<object[]> Cases() => new[]
    {
        // A text field against a number: the number's text, exactly.
        new object[] { "text \"5.0\" vs 5", new Item { Code = "5.0" }, new Rule("Code", ComparisonOperator.Equal, 5), false },
        new object[] { "text \"5.0\" vs 5.0 (double)", new Item { Code = "5.0" }, new Rule("Code", ComparisonOperator.Equal, 5.0), false },
        new object[] { "text \"1e3\" vs 1000", new Item { Code = "1e3" }, new Rule("Code", ComparisonOperator.Equal, 1000), false },
        new object[] { "text \"007\" vs 7", new Item { Code = "007" }, new Rule("Code", ComparisonOperator.Equal, 7), false },
        new object[] { "text \"5\" vs 5", new Item { Code = "5" }, new Rule("Code", ComparisonOperator.Equal, 5), true },
        new object[] { "text \"5.5\" vs 5.5m", new Item { Code = "5.5" }, new Rule("Code", ComparisonOperator.Equal, 5.5m), true },
        new object[] { "text \"5\" NotEqual 5", new Item { Code = "5" }, new Rule("Code", ComparisonOperator.NotEqual, 5), false },
        new object[] { "text \"5\" In [5, 6]", new Item { Code = "5" }, new Rule("Code", ComparisonOperator.In, new object[] { 5, 6 }), true },
        new object[] { "text \"5.0\" In [5, 6]", new Item { Code = "5.0" }, new Rule("Code", ComparisonOperator.In, new object[] { 5, 6 }), false },
        // A number field against text: the text must be a value of the field's type.
        new object[] { "int 5 vs \"5\"", new Item { Qty = 5 }, new Rule("Qty", ComparisonOperator.Equal, "5"), true },
        new object[] { "int 5 vs \"5.0\"", new Item { Qty = 5 }, new Rule("Qty", ComparisonOperator.Equal, "5.0"), false },
        new object[] { "int 1000 vs \"1e3\"", new Item { Qty = 1000 }, new Rule("Qty", ComparisonOperator.Equal, "1e3"), false },
        new object[] { "decimal 5 vs \"5.0\"", new Item { Price = 5m }, new Rule("Price", ComparisonOperator.Equal, "5.0"), true },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void Both_engines_give_the_same_strict_answer(string name, Item item, Rule rule, bool expected)
    {
        var (evaluator, store) = Both(item, rule);
        evaluator.Should().Be(expected, $"{name}: the in-memory engine");
        store.Should().Be(expected, $"{name}: the store filter");
    }
}
