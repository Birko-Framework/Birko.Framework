using System;
using System.Linq;
using System.Linq.Expressions;
using Birko.Data.SQL.Connectors;
using FluentAssertions;
using Xunit;

namespace Birko.Data.SQL.Tests;

/// <summary>
/// TASK-1014 — a comparison neither side of which reads the row is evaluated at parse time. A <c>true</c> result was
/// "no condition" whatever the parent carried, so a NOT around it was dropped: <c>!(1 == 1)</c> (matches no row) parsed
/// to every row. Reachable through the public <see cref="DataBase.ParseConditionExpression"/> with an expression that is
/// not a lambda, which skips the normalizer that would have folded it. A lambda's body is folded first, so the lambda
/// forms are pins that it stays right.
/// </summary>
public class Task1014ConstantComparisonNotTests
{
    private static readonly Expression OneEqualsOne = Expression.Equal(Expression.Constant(1), Expression.Constant(1));
    private static readonly Expression OneEqualsTwo = Expression.Equal(Expression.Constant(1), Expression.Constant(2));

    private static bool? Truth(Expression expr)
    {
        var conditions = Birko.Data.SQL.DataBase.ParseConditionExpression(expr).ToList();
        if (conditions.Count == 0) return true; // no condition: every row
        return conditions.Count == 1 ? AbstractConnectorBase.ConstantTruth(conditions[0]) : null;
    }

    [Fact]
    public void A_negated_true_constant_comparison_matches_no_row()
        => Truth(Expression.Not(OneEqualsOne)).Should().Be(false, "!(1 == 1) is false for every row");

    [Fact]
    public void A_negated_false_constant_comparison_matches_every_row()
        => Truth(Expression.Not(OneEqualsTwo)).Should().Be(true, "!(1 == 2) is true for every row");

    [Fact]
    public void A_true_constant_comparison_matches_every_row()
        => Truth(OneEqualsOne).Should().Be(true);

    [Fact]
    public void A_false_constant_comparison_matches_no_row()
        => Truth(OneEqualsTwo).Should().Be(false);

    [Fact]
    public void A_negated_true_constant_comparison_is_not_a_whole_table_write()
        => AbstractConnectorBase.WouldTargetEveryRow(Birko.Data.SQL.DataBase.ParseConditionExpression(Expression.Not(OneEqualsOne)))
            .Should().BeFalse("a filter that matches no row must not read as every row to the write guard");

    /// <summary>Pin: in a lambda the normalizer folds the comparison before the parser sees it.</summary>
    [Fact]
    public void Pin_in_a_lambda_the_negation_is_kept()
    {
        var one = 1;
        Expression<Func<object, bool>> filter = _ => !(one == 1);
        var conditions = Birko.Data.SQL.DataBase.ParseConditionExpression(filter).ToList();
        conditions.Should().ContainSingle();
        AbstractConnectorBase.ConstantTruth(conditions[0]).Should().Be(false);
    }
}
