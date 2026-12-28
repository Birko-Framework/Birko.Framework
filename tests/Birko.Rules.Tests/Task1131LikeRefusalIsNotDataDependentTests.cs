using System;
using Birko.Rules;
using FluentAssertions;
using Xunit;

namespace Birko.Rules.Tests;

/// <summary>
/// TASK-1131, inverted by TASK-915 (rule 56; the user's decision, 2026-12-28). TASK-1131 made a Like with an interior '%'
/// refused whatever the data, because the in-memory engine refused it only when a group's evaluation reached the leaf. Since
/// TASK-915 the pattern is supported: each case now pins that the in-memory engine and the compiled rule give one answer on a
/// row that decides the group early, and on one that does not.
/// </summary>
public class Task1131LikeRefusalIsNotDataDependentTests
{
    private sealed class Row
    {
        public int Stock { get; set; }
        public string Name { get; set; } = "";
    }

    private static readonly Rule InteriorLike = new("Name", ComparisonOperator.Like, "a%b");

    private static bool Memory(IRule rule, Row row) => new RuleEvaluator().Evaluate(rule, new ObjectRuleContext<Row>(row)).IsMatch;

    private static bool Compiled(IRule rule, Row row) => RuleExpressionConverter.ToExpression<Row>(rule).Compile()(row);

    private static readonly Row[] Rows =
    {
        new() { Stock = 0, Name = "axb" }, new() { Stock = 5, Name = "axb" }, new() { Stock = 5, Name = "bxa" }, new() { Stock = 0, Name = "x" },
    };

    private static void Agree(IRule rule, params bool[] expected)
    {
        Rows.Select(r => Memory(rule, r)).Should().Equal(expected, "in memory");
        Rows.Select(r => Compiled(rule, r)).Should().Equal(expected, "compiled");
    }

    [Fact]
    public void An_AND_group_whose_first_child_fails_answers_alike()
        => Agree(new RuleGroup(LogicOperator.And, new Rule("Stock", ComparisonOperator.GreaterThan, 0), InteriorLike), false, true, false, false);

    [Fact]
    public void An_OR_group_whose_first_child_matches_answers_alike()
        => Agree(new RuleGroup(LogicOperator.Or, new Rule("Stock", ComparisonOperator.GreaterThan, 0), InteriorLike), true, true, true, false);

    [Fact]
    public void A_nested_group_answers_alike()
        => Agree(new RuleGroup(LogicOperator.And, new Rule("Stock", ComparisonOperator.GreaterThan, 0),
            new RuleGroup(LogicOperator.Or, new Rule("Name", ComparisonOperator.Equal, "x"), InteriorLike)), false, true, false, false);

    [Fact]
    public void A_disabled_Like_is_skipped_as_both_runners_skip_it()
        => Agree(new RuleGroup(LogicOperator.And, new Rule("Stock", ComparisonOperator.GreaterThan, 0),
            new Rule("Name", ComparisonOperator.Like, "a%b") { IsEnabled = false }), false, true, true, false);
}
