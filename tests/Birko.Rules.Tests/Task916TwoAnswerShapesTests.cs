using System;
using System.Linq;
using Birko.Rules;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Rules.Tests;

/// <summary>
/// TASK-916: the rule shapes TASK-882 left with two answers, measured in both engines (the in-memory
/// <see cref="RuleEvaluator"/> and the compiled <see cref="RuleExpressionConverter"/>) and pinned to one answer each.
/// </summary>
public class Task916TwoAnswerShapesTests(ITestOutputHelper output)
{
    public enum State { Open, Closed }

    public sealed class Row
    {
        public string Name { get; set; } = "";
        public State? OptState { get; set; }
    }

    private static readonly Row[] Rows =
    {
        new() { Name = "05", OptState = null },
        new() { Name = "5", OptState = State.Open },
        new() { Name = "apple", OptState = State.Closed },
        new() { Name = "Banana", OptState = null },
    };

    private (string Memory, string Compiled) Both(Rule rule)
    {
        string Memory()
        {
            try { return string.Join(",", Rows.Where(r => new RuleEvaluator().Evaluate(rule, new ObjectRuleContext<Row>(r)).IsMatch).Select(r => r.Name)); }
            catch (Exception e) { return "threw " + e.GetType().Name; }
        }
        string Compiled()
        {
            try { var f = RuleExpressionConverter.ToExpression<Row>(rule).Compile(); return string.Join(",", Rows.Where(f).Select(r => r.Name)); }
            catch (Exception e) { return "threw " + e.GetType().Name; }
        }
        var both = (Memory(), Compiled());
        output.WriteLine($"{rule.Field} {rule.Operator} {rule.Value}: memory [{both.Item1}] compiled [{both.Item2}]");
        return both;
    }

    [Fact]
    public void An_unconvertible_value_on_a_null_member_answers_alike()
    {
        var (memory, compiled) = Both(new Rule("OptState", ComparisonOperator.NotEqual, "Bogus"));
        memory.Should().Be(compiled);
    }

    [Theory]
    [InlineData(ComparisonOperator.GreaterThan, "B", "apple,Banana")]          // culture took only Banana
    [InlineData(ComparisonOperator.LessThanOrEqual, "B", "05,5")]
    [InlineData(ComparisonOperator.GreaterThanOrEqual, "apple", "apple")]
    public void A_string_ordering_is_ordinal_in_both(ComparisonOperator op, string value, string expected)
    {
        var (memory, compiled) = Both(new Rule("Name", op, value));
        memory.Should().Be(expected, "ordinal: 'B' (66) sorts below 'a' (97)");
        compiled.Should().Be(expected);
    }

    [Fact]
    public void A_negated_string_ordering_is_ordinal_in_both()
    {
        var (memory, compiled) = Both(new Rule("Name", ComparisonOperator.GreaterThan, "B") { IsNegated = true });
        memory.Should().Be("05,5");
        compiled.Should().Be("05,5");
    }

    [Fact]
    public void A_number_against_a_text_field_answers_alike()
    {
        var (memory, compiled) = Both(new Rule("Name", ComparisonOperator.Equal, 5));
        memory.Should().Be(compiled);
    }
}
