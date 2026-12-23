using System;
using Birko.Rules;
using FluentAssertions;
using Xunit;

namespace Birko.Rules.Tests;

/// <summary>
/// TASK-1131: a Like with an interior '%' is refused whatever the data (RuleLikePattern's promise). The in-memory engine
/// refused it only when evaluation reached the leaf, and a group stops at its first deciding child, so the same rule threw
/// on some rows and not on others; the compiled rule always threw. Each case runs on a row that decides the group early.
/// </summary>
public class Task1131LikeRefusalIsNotDataDependentTests
{
    private sealed class Row
    {
        public int Stock { get; set; }
        public string Name { get; set; } = "";
    }

    private static readonly Rule BadLike = new("Name", ComparisonOperator.Like, "a%b");

    private static Action Evaluating(IRule rule, Row row) => () => new RuleEvaluator().Evaluate(rule, new ObjectRuleContext<Row>(row));

    [Fact]
    public void An_AND_group_whose_first_child_fails_still_refuses_the_pattern()
    {
        var group = new RuleGroup(LogicOperator.And, new Rule("Stock", ComparisonOperator.GreaterThan, 0), BadLike);
        Evaluating(group, new Row { Stock = 0 }).Should().Throw<NotSupportedException>("the AND is decided by Stock, before the Like");
        Evaluating(group, new Row { Stock = 5 }).Should().Throw<NotSupportedException>();
    }

    [Fact]
    public void An_OR_group_whose_first_child_matches_still_refuses_the_pattern()
    {
        var group = new RuleGroup(LogicOperator.Or, new Rule("Stock", ComparisonOperator.GreaterThan, 0), BadLike);
        Evaluating(group, new Row { Stock = 5 }).Should().Throw<NotSupportedException>("the OR is decided by Stock, before the Like");
    }

    [Fact]
    public void A_nested_group_is_checked_too()
    {
        var group = new RuleGroup(LogicOperator.And, new Rule("Stock", ComparisonOperator.GreaterThan, 0),
            new RuleGroup(LogicOperator.Or, new Rule("Name", ComparisonOperator.Equal, "x"), BadLike));
        Evaluating(group, new Row { Stock = 0 }).Should().Throw<NotSupportedException>();
    }

    [Fact]
    public void The_compiled_rule_agrees()
    {
        var group = new RuleGroup(LogicOperator.And, new Rule("Stock", ComparisonOperator.GreaterThan, 0), BadLike);
        FluentActions.Invoking(() => RuleExpressionConverter.ToExpression<Row>(group)).Should().Throw<NotSupportedException>();
    }

    [Fact]
    public void A_disabled_bad_Like_is_skipped_as_both_runners_skip_it()
    {
        var group = new RuleGroup(LogicOperator.And, new Rule("Stock", ComparisonOperator.GreaterThan, 0),
            new Rule("Name", ComparisonOperator.Like, "a%b") { IsEnabled = false });
        Evaluating(group, new Row { Stock = 5 }).Should().NotThrow();
        new RuleEvaluator().Evaluate(group, new ObjectRuleContext<Row>(new Row { Stock = 5 })).IsMatch.Should().BeTrue();
        FluentActions.Invoking(() => RuleExpressionConverter.ToExpression<Row>(group)).Should().NotThrow();
    }
}
