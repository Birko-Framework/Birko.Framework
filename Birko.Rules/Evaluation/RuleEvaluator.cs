using System.Collections.Generic;
using System.Linq;

namespace Birko.Rules;

/// <summary>
/// Default rule evaluator. Stateless, singleton-safe.
/// </summary>
public class RuleEvaluator : IRuleEvaluator
{
    public RuleResult Evaluate(IRule rule, IRuleContext context)
    {
        RefuseUnsupportedPatterns(rule);
        return Evaluate(rule, context, negate: false);
    }

    /// <summary>
    /// TASK-1131: refuses, before anything is evaluated, every enabled Like leaf whose pattern no runner can express
    /// (an interior <c>%</c>, <see cref="RuleLikePattern"/>), whatever the data. The leaf refused it only when reached, and a
    /// group stops at its first deciding child, so <c>A AND Name Like "a%b"</c> threw only on rows where A held, while the
    /// compiled rule (RuleExpressionConverter, which builds every child) always threw. Disabled rules are skipped, as both
    /// runners skip them.
    /// </summary>
    private static void RefuseUnsupportedPatterns(IRule rule)
    {
        if (!rule.IsEnabled)
            return;
        switch (rule)
        {
            case Rule { Operator: ComparisonOperator.Like } leaf:
                RuleLikePattern.Parse(leaf.Value, leaf.Field);
                break;
            case RuleGroup group:
                foreach (var child in RuleExpressionConverter.Snapshot(group.Rules))
                    RefuseUnsupportedPatterns(child);
                break;
        }
    }

    /// <param name="negate">
    /// Whether an enclosing negated group inverts this rule. Negation is pushed down to the leaves (De Morgan),
    /// where an answer the comparison could not give is never inverted — inverting a whole group's result would
    /// turn such a leaf's "no" into a match (SH-H045; the leaf rule is SH-H043/SH-H044).
    /// </param>
    private RuleResult Evaluate(IRule rule, IRuleContext context, bool negate)
    {
        if (!rule.IsEnabled)
            return RuleResult.NoMatch(rule);

        return rule switch
        {
            Rule leaf => EvaluateLeaf(leaf, context, negate),
            RuleGroup group => EvaluateGroup(group, context, negate),
            _ => RuleResult.NoMatch(rule)
        };
    }

    public IReadOnlyList<RuleResult> EvaluateAll(IEnumerable<IRule> rules, IRuleContext context)
    {
        return rules.Select(r => Evaluate(r, context)).ToList();
    }

    public IReadOnlyList<RuleResult> EvaluateMatches(IEnumerable<IRule> rules, IRuleContext context)
    {
        return rules
            .Select(r => Evaluate(r, context))
            .Where(r => r.IsMatch)
            .ToList();
    }

    public IReadOnlyList<RuleResult> Evaluate(RuleSet ruleSet, IRuleContext context)
    {
        if (!ruleSet.IsEnabled)
            return [];

        // SH-M370 (TASK-156): a snapshot, so a reload mutating the list does not throw mid-enumeration.
        return EvaluateMatches(RuleExpressionConverter.Snapshot(ruleSet.Rules), context);
    }

    private static RuleResult EvaluateLeaf(Rule rule, IRuleContext context, bool negate)
    {
        // The leaf's own flag and an enclosing negated group's cancel out: NOT(NOT a) is a.
        var negated = rule.IsNegated != negate;

        // TASK-882: a Like pattern with an interior '%' is refused by name on the rule alone, whatever the data, as the
        // compiled rule and the SQL rule refuse it. It matched nothing here, where SQL matched the literal text.
        if (rule.Operator == ComparisonOperator.Like)
            RuleLikePattern.Parse(rule.Value, rule.Field);

        // TASK-144 (SH-M297): on a context whose fields are fixed by a type, a field it cannot reach (no such property, or
        // a null intermediate of a nested path) has no value at all. It matches nothing, negated or not, as the store
        // filter answers. Only an open context (a dictionary) reads a missing field as null for the null checks.
        if (context.HasFixedFields && !context.TryGetValue(rule.Field, out _))
            return RuleResult.NoMatch(rule);

        // IsNull/IsNotNull don't need the field to exist
        if (rule.Operator is ComparisonOperator.IsNull or ComparisonOperator.IsNotNull)
        {
            context.TryGetValue(rule.Field, out var nullCheckValue);
            var nullResult = ComparisonHelper.Compare(nullCheckValue, rule.Operator, null);
            nullResult = negated ? !nullResult : nullResult;
            return nullResult ? RuleResult.Match(rule, nullCheckValue) : RuleResult.NoMatch(rule, nullCheckValue);
        }

        // Field must exist for other operators
        if (!context.TryGetValue(rule.Field, out var actual))
            return RuleResult.NoMatch(rule);

        // TASK-916 (the user's decision): on a null member the value has nothing to be aligned with, so it is converted to the
        // field's declared type, as the compiled rule converts it; a value that does not convert matches nothing, negated or
        // not. `OptState NotEqual "Bogus"` matched every null row here, and nothing compiled.
        if (actual is null && rule.Value is not null && context.FieldType(rule.Field) is { } declared
            && rule.Operator is ComparisonOperator.Equal or ComparisonOperator.NotEqual or ComparisonOperator.GreaterThan
                or ComparisonOperator.GreaterThanOrEqual or ComparisonOperator.LessThan or ComparisonOperator.LessThanOrEqual
            && !RuleValueConverter.TryConvert(rule.Value, declared, out _))
            return RuleResult.NoMatch(rule, actual);

        var match = ComparisonHelper.Compare(actual, rule.Operator, rule.Value, rule.UpperValue);

        // Negate only an answer the comparison could actually give. A `false` meaning "this operator does
        // not apply to this member" must NOT invert to a match — that is how a string operator on an int
        // became "every row" on the expression side (SH-H043/SH-H044, TASK-116), and this engine had the
        // identical hole: `IsNegated ? !match : match` treated both kinds of false alike.
        if (negated && ComparisonHelper.CanEvaluate(actual, rule.Operator, rule.Value, rule.UpperValue))
            match = !match;

        return match ? RuleResult.Match(rule, actual) : RuleResult.NoMatch(rule, actual);
    }

    /// <summary>
    /// Evaluates a group's enabled children; a negated group by De Morgan (see <c>Evaluate</c>'s <c>negate</c>).
    /// An empty or all-disabled group matches nothing, negated or not.
    /// </summary>
    private RuleResult EvaluateGroup(RuleGroup group, IRuleContext context, bool negate)
    {
        if (group.Rules.Count == 0)
            return RuleResult.NoMatch(group);

        var negated = group.IsNegated != negate;
        var conjunction = (group.Logic == LogicOperator.And) != negated;

        // Skip disabled children so a disabled child neither fails an AND group nor is otherwise
        // treated as a non-match — mirroring RuleExpressionConverter.BuildGroupExpression, which
        // drops disabled children from the AndAlso/OrElse combination and, since TASK-558, negates by
        // De Morgan exactly as this method does.
        var evaluatedAny = false;

        if (conjunction)
        {
            foreach (var child in RuleExpressionConverter.Snapshot(group.Rules))
            {
                if (!child.IsEnabled)
                    continue;

                evaluatedAny = true;
                var result = Evaluate(child, context, negated);
                if (!result.IsMatch)
                    return RuleResult.NoMatch(group);
            }
            // An empty or all-disabled group carries no effective constraint; treated as NoMatch,
            // consistent with the empty-group rule above.
            return evaluatedAny ? RuleResult.Match(group) : RuleResult.NoMatch(group);
        }
        else // Or
        {
            foreach (var child in RuleExpressionConverter.Snapshot(group.Rules))
            {
                if (!child.IsEnabled)
                    continue;

                var result = Evaluate(child, context, negated);
                if (result.IsMatch)
                    return RuleResult.Match(group, result.ActualValue);
            }
            return RuleResult.NoMatch(group);
        }
    }
}
