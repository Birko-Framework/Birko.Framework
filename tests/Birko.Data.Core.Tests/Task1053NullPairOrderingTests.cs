using System;
using System.Linq;
using System.Linq.Expressions;
using Birko.Data.Expressions;
using FluentAssertions;
using Xunit;

namespace Birko.Data.Core.Tests;

/// <summary>
/// TASK-1053 — <see cref="NullOrderingFold"/> guards an ordering of two values read from the row with <c>!= null</c> on
/// each operand that can be null, which is what C# means by it, so a backend whose own null semantics differ (MongoDB,
/// Cosmos DB) cannot get it wrong. Each rewritten filter is compiled and run against the original over every null pattern.
/// </summary>
public class Task1053NullPairOrderingTests
{
    public sealed class Row
    {
        public int? A { get; set; }
        public int? B { get; set; }
        public int N { get; set; }
        public char? C { get; set; }
        public char? D { get; set; }
    }

    private static readonly Row[] Rows =
    {
        new() { A = 5, B = 3, N = 5, C = 'b', D = 'a' }, new() { A = 1, B = 3, N = 1, C = 'a', D = 'b' },
        new() { A = 3, B = 3, N = 3, C = 'a', D = 'a' }, new() { A = 5, B = null, N = 5, C = 'b', D = null },
        new() { A = null, B = 3, N = 0, C = null, D = 'a' }, new() { A = null, B = null, N = 0, C = null, D = null },
    };

    private static int NullGuards(Expression e)
    {
        var count = 0;
        new Finder(n => { if (n is BinaryExpression { NodeType: ExpressionType.NotEqual, Right: ConstantExpression { Value: null } }) count++; }).Visit(e);
        return count;
    }

    private sealed class Finder(Action<Expression> seen) : ExpressionVisitor
    {
        public override Expression? Visit(Expression? node)
        {
            if (node != null) seen(node);
            return base.Visit(node);
        }
    }

    public static TheoryData<string, int> Orderings() => new()
    {
        { "A > B", 2 }, { "A >= B", 2 }, { "A < B", 2 }, { "A <= B", 2 }, { "!(A > B)", 2 }, { "A > B || N == 0", 2 },
        { "N > B", 1 }, { "B < N", 1 }, { "C > D", 2 },
    };

    private static Expression<Func<Row, bool>> Filter(string name) => name switch
    {
        "A > B" => x => x.A > x.B,
        "A >= B" => x => x.A >= x.B,
        "A < B" => x => x.A < x.B,
        "A <= B" => x => x.A <= x.B,
        "!(A > B)" => x => !(x.A > x.B),
        "A > B || N == 0" => x => x.A > x.B || x.N == 0,
        "N > B" => x => x.N > x.B,
        "B < N" => x => x.B < x.N,
        "C > D" => x => x.C > x.D,
        _ => throw new ArgumentException(name),
    };

    [Theory]
    [MemberData(nameof(Orderings))]
    public void A_two_column_ordering_is_guarded_and_means_what_it_meant(string name, int guards)
    {
        var filter = Filter(name);
        var rewritten = NullOrderingFold.Rewrite(filter)!;

        NullGuards(rewritten.Body).Should().Be(guards, $"each operand that can be null is guarded: {rewritten}");
        Rows.Where(rewritten.Compile()).Should().Equal(Rows.Where(filter.Compile()), name);
    }

    [Fact]
    public void An_ordering_against_a_value_is_left_alone()
    {
        Expression<Func<Row, bool>> filter = x => x.A > 3;
        int? three = 3;
        Expression<Func<Row, bool>> captured = x => x.A >= three;

        NullOrderingFold.Rewrite(filter).Should().BeSameAs(filter);
        NullOrderingFold.Rewrite(captured).Should().BeSameAs(captured);
    }

    [Fact]
    public void An_ordering_of_two_non_nullable_columns_is_left_alone()
    {
        Expression<Func<Row, bool>> filter = x => x.N > x.N + 1;

        NullOrderingFold.Rewrite(filter).Should().BeSameAs(filter);
    }

    [Fact]
    public void An_ordering_against_null_still_folds_to_false()
    {
        int? nul = null;
        Expression<Func<Row, bool>> filter = x => x.A > nul;

        NullOrderingFold.MatchesNothing(NullOrderingFold.Rewrite(filter)).Should().BeTrue();
    }
}
