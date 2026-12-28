using System;
using Birko.Rules;
using FluentAssertions;
using Xunit;

namespace Birko.Rules.Tests;

/// <summary>
/// TASK-1132, inverted by TASK-915 (rule 56; the user's decision). TASK-1132 made an interior-'%' Like on a field the model
/// does not have refused by both engines. Since TASK-915 the pattern is supported, so such a rule is like any rule on an
/// unknown field: it matches nothing, in memory and compiled.
/// </summary>
public class Task1132LikeRefusalOnUnknownFieldTests
{
    private sealed class Row
    {
        public string Name { get; set; } = "";
    }

    private static readonly Rule InteriorLikeOnMissing = new("Missing", ComparisonOperator.Like, "a%b");

    [Fact]
    public void The_in_memory_engine_matches_nothing()
        => new RuleEvaluator().Evaluate(InteriorLikeOnMissing, new ObjectRuleContext<Row>(new Row { Name = "axb" })).IsMatch.Should().BeFalse();

    [Fact]
    public void The_compiled_rule_matches_nothing_too()
        => RuleExpressionConverter.ToExpression<Row>(InteriorLikeOnMissing).Compile()(new Row { Name = "axb" }).Should().BeFalse();

    [Fact]
    public void A_good_pattern_on_an_unknown_field_still_matches_nothing()
    {
        var predicate = RuleExpressionConverter.ToExpression<Row>(new Rule("Missing", ComparisonOperator.Like, "a%")).Compile();
        predicate(new Row { Name = "abc" }).Should().BeFalse();
    }
}
