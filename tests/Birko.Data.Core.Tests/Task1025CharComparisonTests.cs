using System;
using System.Linq;
using System.Linq.Expressions;
using Birko.Data.Expressions;
using FluentAssertions;
using Xunit;

namespace Birko.Data.Core.Tests;

/// <summary>
/// TASK-1025 — <see cref="CharComparison"/>: the compiler widens a char comparison to int, the normalizer narrows an
/// equality back to the characters, and an ordering is left for a text-storing backend to refuse. Each narrowed filter must
/// still mean what the original meant, so both are compiled and run over every char row.
/// </summary>
public class Task1025CharComparisonTests
{
    public sealed class Row
    {
        public char Letter { get; set; }
        public char? Opt { get; set; }
    }

    private static readonly Row[] Rows =
    {
        new() { Letter = 'h', Opt = 'h' }, new() { Letter = 'H', Opt = null }, new() { Letter = 'a', Opt = 'H' },
        new() { Letter = '\0', Opt = '￿' },
    };

    private static readonly char Captured = 'h';

    private static Expression<Func<Row, bool>> Narrowed(Expression<Func<Row, bool>> filter)
        => Expression.Lambda<Func<Row, bool>>(ExpressionNormalizer.Normalize(filter.Body)!, filter.Parameters);

    private static bool HasConvert(Expression e)
    {
        var found = false;
        new Finder(n => found |= n.NodeType == ExpressionType.Convert && (n.Type == typeof(int) || n.Type == typeof(int?))).Visit(e);
        return found;
    }

    private sealed class Finder(Action<Expression> seen) : ExpressionVisitor
    {
        public override Expression? Visit(Expression? node)
        {
            if (node != null) seen(node);
            return base.Visit(node);
        }
    }

    public static TheoryData<string> Equalities() => new()
    {
        "Letter == 'h'", "'h' == Letter", "Letter != 'h'", "Letter == captured", "Opt == 'h'", "Opt != 'h'", "Opt == null",
        "Opt == Letter", "Letter != Opt",
    };

    private static Expression<Func<Row, bool>> Equality(string name) => name switch
    {
        "Letter == 'h'" => x => x.Letter == 'h',
        "'h' == Letter" => x => 'h' == x.Letter,
        "Letter != 'h'" => x => x.Letter != 'h',
        "Letter == captured" => x => x.Letter == Captured,
        "Opt == 'h'" => x => x.Opt == 'h',
        "Opt != 'h'" => x => x.Opt != 'h',
        "Opt == null" => x => x.Opt == null,
        "Opt == Letter" => x => x.Opt == x.Letter,
        "Letter != Opt" => x => x.Letter != x.Opt,
        _ => throw new ArgumentException(name),
    };

    [Theory]
    [MemberData(nameof(Equalities))]
    public void An_equality_compares_the_characters_and_means_what_it_meant(string name)
    {
        var filter = Equality(name);
        var narrowed = Narrowed(filter);

        HasConvert(narrowed.Body).Should().BeFalse($"{name} no longer compares widened ints: {narrowed}");
        Rows.Where(narrowed.Compile()).Should().Equal(Rows.Where(filter.Compile()), name);
    }

    [Fact]
    public void A_code_no_char_has_is_the_constant_answer_CSharp_gives()
    {
        Expression<Func<Row, bool>> never = x => x.Letter == -1;
        Expression<Func<Row, bool>> always = x => x.Opt != 70000;

        Narrowed(never).Body.Should().BeOfType<ConstantExpression>().Which.Value.Should().Be(false);
        Narrowed(always).Body.Should().BeOfType<ConstantExpression>().Which.Value.Should().Be(true);
        Rows.Count(never.Compile()).Should().Be(0);
        Rows.Count(always.Compile()).Should().Be(Rows.Length, "a null char? differs from 70000 too");
    }

    [Fact]
    public void Cosmos_DBs_narrowing_of_a_whole_filter_matches_the_normalizers()
    {
        Expression<Func<Row, bool>> filter = x => x.Letter == 'h' || x.Opt != x.Letter;

        var narrowed = CharComparison.Narrow(filter)!;

        HasConvert(narrowed.Body).Should().BeFalse(narrowed.ToString());
        Rows.Where(narrowed.Compile()).Should().Equal(Rows.Where(filter.Compile()));
    }

    [Fact]
    public void A_filter_with_no_char_equality_is_returned_by_reference()
    {
        Expression<Func<Row, bool>> filter = x => x.Letter < 'b';

        CharComparison.Narrow(filter).Should().BeSameAs(filter);
    }

    [Theory]
    [InlineData("<")]
    [InlineData("<=")]
    [InlineData(">")]
    [InlineData(">=")]
    public void An_ordering_is_left_widened_and_refused_by_name(string op)
    {
        Expression<Func<Row, bool>> filter = op switch
        {
            "<" => x => x.Letter < 'b',
            "<=" => x => x.Opt <= 'b',
            ">" => x => x.Letter > x.Opt,
            _ => x => 'b' >= x.Letter,
        };

        var narrowed = Narrowed(filter);
        CharComparison.IsOrdering(narrowed.Body).Should().BeTrue("the normalizer leaves an ordering for the backend to judge");
        FluentActions.Invoking(() => CharComparison.RequireNoOrdering(narrowed, "a text store")).Should()
            .Throw<NotSupportedException>().WithMessage("*ordering comparison of a char*a text store*");
    }

    [Fact]
    public void An_ordering_of_ints_is_no_char_ordering()
    {
        Expression<Func<Row, bool>> filter = x => (int)x.Letter + 1 > 98;

        FluentActions.Invoking(() => CharComparison.RequireNoOrdering(filter, "a text store")).Should().NotThrow(
            "an arithmetic operand is no widened char; whether a backend translates arithmetic is its own question");
    }
}
