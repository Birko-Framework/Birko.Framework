using System; using System.Collections.Generic; using System.Linq; using System.Threading; using System.Threading.Tasks; using FluentAssertions; using Xunit;
using System.Collections;
using System.Reflection;
namespace Birko.Rules.Tests;
/// <summary>TASK-181: low spec-harvest findings in Birko.Rules (verdicts in SPEC-HARVEST-FINDINGS-2026-07-30.md).</summary>
public class Task181RulesLowFindingsTests
{
    private sealed class CustomRule181 : IRule
    {
        public string? Name => "custom"; public string? Description => null;
        public RuleSeverity Severity => default; public bool IsEnabled => true;
    }
    public class Row { public string? Name { get; set; } public DayOfWeek Day { get; set; } public Odd? Odd { get; set; } }
    public class Odd { public override string? ToString() => null; }
    public class BaseModel { public int Code { get; set; } }
    public class Derived : BaseModel { public new string Code { get; set; } = ""; }
    public class TwoCases { public string Name { get; set; } = "a"; public string name { get; set; } = "b"; }

    [Fact] // SH-L328
    public void A_custom_IRule_is_refused_by_both_engines()
    {
        var rule = new CustomRule181();
        ((Action)(() => new RuleEvaluator().Evaluate(rule, new ObjectRuleContext<Row>(new Row())))).Should().Throw<NotSupportedException>().WithMessage("*CustomRule181*");
        ((Action)(() => RuleExpressionConverter.ToExpression<Row>(rule))).Should().Throw<NotSupportedException>();
    }

    // Asks for this test's own key, never the cache's size: the cache is process-wide, and parallel test classes add to it
    // (rule 61; counting failed in CI).
    private static bool Cached(Type t, object key)
    {
        var f = t.GetField("PathCache", BindingFlags.NonPublic | BindingFlags.Static)!;
        return ((IDictionary)f.GetValue(null)!).Contains(key);
    }

    [Fact] // SH-L329
    public void An_unknown_field_is_not_cached()
    {
        var field = "nope" + Guid.NewGuid().ToString("N");
        RuleExpressionConverter.ToExpression<Row>(new Rule(field, ComparisonOperator.Equal, "x")).Compile()(new Row()).Should().BeFalse();
        Cached(typeof(RuleExpressionConverter), (typeof(Row), field)).Should().BeFalse();
        new ObjectRuleContext<Row>(new Row()).TryGetValue(field, out _).Should().BeFalse();
        Cached(typeof(ObjectRuleContext<Row>), field).Should().BeFalse();
        // and a resolved path is cached, so the check above can see an entry when there is one
        new ObjectRuleContext<Row>(new Row()).TryGetValue("Name", out _).Should().BeTrue();
        Cached(typeof(ObjectRuleContext<Row>), "Name").Should().BeTrue();
    }

    [Fact] // SH-L330
    public void A_hidden_base_property_resolves_to_the_derived_one()
    {
        var rule = new Rule("code", ComparisonOperator.Equal, "x");
        RuleExpressionConverter.ToExpression<Derived>(rule).Compile()(new Derived { Code = "x" }).Should().BeTrue();
        new RuleEvaluator().Evaluate(rule, new ObjectRuleContext<Derived>(new Derived { Code = "x" })).IsMatch.Should().BeTrue();
    }

    [Fact] // SH-L330
    public void Two_properties_differing_in_case_resolve_by_exact_case_and_otherwise_are_refused()
    {
        RuleExpressionConverter.ToExpression<TwoCases>(new Rule("name", ComparisonOperator.Equal, "b")).Compile()(new TwoCases()).Should().BeTrue();
        ((Action)(() => RuleExpressionConverter.ToExpression<TwoCases>(new Rule("NAME", ComparisonOperator.Equal, "b"))))
            .Should().Throw<InvalidOperationException>().WithMessage("*NAME*more than one*");
    }

    [Fact] // SH-L331
    public void A_bool_does_not_name_an_enum_member()
    {
        var rule = new Rule("Day", ComparisonOperator.Equal, true);
        var monday = new Row { Day = DayOfWeek.Monday };
        new RuleEvaluator().Evaluate(rule, new ObjectRuleContext<Row>(monday)).IsMatch.Should().BeFalse();
        RuleExpressionConverter.ToExpression<Row>(rule).Compile()(monday).Should().BeFalse();
    }

    [Fact] // SH-L333
    public void An_or_group_match_names_the_child_that_matched()
    {
        var a = new Rule("Name", ComparisonOperator.Equal, "a");
        var b = new Rule("Name", ComparisonOperator.Equal, "b");
        var result = new RuleEvaluator().Evaluate(new RuleGroup(LogicOperator.Or, a, b), new ObjectRuleContext<Row>(new Row { Name = "b" }));
        result.IsMatch.Should().BeTrue();
        result.Metadata![RuleResult.MatchedRuleKey].Should().BeSameAs(b);
    }

    [Fact] // SH-L334
    public void Null_names_and_fields_are_refused_by_name()
    {
        ((Action)(() => new Rule(null!, ComparisonOperator.Equal, 1))).Should().Throw<ArgumentNullException>().WithParameterName("field");
        ((Action)(() => new RuleSet(null!))).Should().Throw<ArgumentNullException>().WithParameterName("name");
    }

    [Theory, InlineData(ComparisonOperator.Contains), InlineData(ComparisonOperator.StartsWith), InlineData(ComparisonOperator.EndsWith)] // SH-L335
    public void A_value_whose_ToString_is_null_matches_no_string_operator(ComparisonOperator op)
    {
        // The member is text; the rule's value is an object whose ToString() is null. A non-string member never reaches it.
        var act = () => new RuleEvaluator().Evaluate(new Rule("Name", op, new Odd()), new ObjectRuleContext<Row>(new Row { Name = "abc" }));
        act.Should().NotThrow().Which.IsMatch.Should().BeFalse();
    }
}
