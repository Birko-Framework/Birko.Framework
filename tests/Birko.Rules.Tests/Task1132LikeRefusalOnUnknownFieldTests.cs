using System;
using Birko.Rules;
using FluentAssertions;
using Xunit;

namespace Birko.Rules.Tests;

/// <summary>
/// TASK-1132: a Like with an interior '%' on a field the model does not have is refused by both engines. The compiled rule
/// answered match-nothing for the unknown field before parsing the pattern, while the in-memory engine refuses every bad
/// pattern first (TASK-1131), so the same rule threw in memory and silently matched nothing as a store filter.
/// </summary>
public class Task1132LikeRefusalOnUnknownFieldTests
{
    private sealed class Row
    {
        public string Name { get; set; } = "";
    }

    private static readonly Rule BadLikeOnMissing = new("Missing", ComparisonOperator.Like, "a%b");

    [Fact]
    public void The_in_memory_engine_refuses_it()
        => FluentActions.Invoking(() => new RuleEvaluator().Evaluate(BadLikeOnMissing, new ObjectRuleContext<Row>(new Row())))
            .Should().Throw<NotSupportedException>();

    [Fact]
    public void The_compiled_rule_refuses_it_too()
        => FluentActions.Invoking(() => RuleExpressionConverter.ToExpression<Row>(BadLikeOnMissing))
            .Should().Throw<NotSupportedException>();

    [Fact]
    public void A_good_pattern_on_an_unknown_field_still_matches_nothing()
    {
        var predicate = RuleExpressionConverter.ToExpression<Row>(new Rule("Missing", ComparisonOperator.Like, "a%")).Compile();
        predicate(new Row { Name = "abc" }).Should().BeFalse();
    }
}
