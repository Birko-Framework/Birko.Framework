using System;
using System.Linq.Expressions;

namespace Birko.Data.Expressions;

/// <summary>
/// TASK-1025 — the compiler's widening of a <see cref="char"/> comparison, recognised in one place. C# has no comparison
/// operators on <see cref="char"/>, so <c>x.Letter == 'h'</c> and <c>x.Letter &lt; 'b'</c> are compiled as comparisons of
/// both sides widened to <see cref="int"/> (<c>Convert(x.Letter, Int32) == 104</c>). The <see cref="ExpressionNormalizer"/>
/// narrows an equality back to a char comparison; an ordering it leaves, and a translator for a backend that stores a char
/// as text refuses it through <see cref="RefuseOrdering"/> (the user's decision): no such backend orders text by character
/// code by default, so a translated ordering would give other rows than C#.
/// </summary>
public static class CharComparison
{
    /// <summary>
    /// The char operand <paramref name="e"/> widens (<c>Convert(c, Int32)</c> or <c>Int32?</c>), or null. A <c>char</c> met
    /// by a <c>char?</c> is widened twice, <c>Convert(Convert(c, Int32), Int32?)</c>.
    /// </summary>
    public static Expression? WidenedOperand(Expression e)
    {
        if (e is not UnaryExpression { NodeType: ExpressionType.Convert, Method: null } convert
            || (convert.Type != typeof(int) && convert.Type != typeof(int?)))
            return null;
        var operand = convert.Operand;
        if (operand.Type == typeof(char) || operand.Type == typeof(char?)) return operand;
        return convert.Type == typeof(int?) && operand.Type == typeof(int) ? WidenedOperand(operand) : null;
    }

    /// <summary>
    /// Undoes the compiler's widening of a char equality: <c>Convert(x.Letter, Int32) == 104</c> becomes
    /// <c>x.Letter == 'h'</c>, which means the same, since two chars are equal exactly when their codes are. Before, a
    /// translator compared the stored character with the number: SQL refused it, and Elasticsearch, RavenDB and Cosmos DB
    /// matched nothing (measured). A constant that is no character code (below 0 or above U+FFFF) equals no char, so the
    /// comparison is the constant answer C# gives. Any other <paramref name="node"/> is returned as it is.
    /// </summary>
    public static Expression NarrowEquality(BinaryExpression node)
    {
        if (node.NodeType is not (ExpressionType.Equal or ExpressionType.NotEqual) || node.Method != null) return node;
        var left = WidenedOperand(node.Left);
        var right = WidenedOperand(node.Right);
        if (left == null && right == null) return node;

        var isEqual = node.NodeType == ExpressionType.Equal;
        // Both widened: two chars, or a char and a captured char (a closure member, which Cosmos DB sees unevaluated).
        if (left != null && right != null) return Compare(isEqual, left, right);

        var other = left != null ? node.Right : node.Left;
        if (other is not ConstantExpression constant) return node;

        Expression value;
        if (constant.Value == null)
        {
            value = Expression.Constant(null, typeof(char?));
        }
        else if (constant.Value is int code)
        {
            // A code no char has: == is never true; != is true (a null char? differs from it too, as C# says).
            if (code < char.MinValue || code > char.MaxValue) return Expression.Constant(!isEqual);
            value = Expression.Constant((char)code, typeof(char));
        }
        else
        {
            return node;
        }

        return left != null ? Compare(isEqual, left, value) : Compare(isEqual, value, right!);
    }

    /// <summary>
    /// <see cref="NarrowEquality"/> over a whole filter, for a backend that does not run the <see cref="ExpressionNormalizer"/>
    /// (Cosmos DB). Returns <paramref name="filter"/> by reference when it holds no char equality.
    /// </summary>
    public static Expression<Func<T, bool>>? Narrow<T>(Expression<Func<T, bool>>? filter)
    {
        if (filter == null) return null;
        var body = new Narrower().Visit(filter.Body)!;
        return ReferenceEquals(body, filter.Body) ? filter : Expression.Lambda<Func<T, bool>>(body, filter.Parameters);
    }

    /// <summary><c>a == b</c> (or <c>!=</c>) of two chars, the non-nullable one lifted when only one is nullable.</summary>
    private static Expression Compare(bool isEqual, Expression a, Expression b)
    {
        if (a.Type != b.Type)
        {
            if (a.Type == typeof(char)) a = Expression.Convert(a, typeof(char?));
            if (b.Type == typeof(char)) b = Expression.Convert(b, typeof(char?));
        }
        return isEqual ? Expression.Equal(a, b) : Expression.NotEqual(a, b);
    }

    private sealed class Narrower : ExpressionVisitor
    {
        protected override Expression VisitBinary(BinaryExpression node)
        {
            var visited = base.VisitBinary(node);
            return visited is BinaryExpression binary ? NarrowEquality(binary) : visited;
        }
    }

    /// <summary>Whether <paramref name="node"/> is <c>&lt;</c>, <c>&lt;=</c>, <c>&gt;</c> or <c>&gt;=</c> with a widened char operand.</summary>
    public static bool IsOrdering(Expression node)
        => node is BinaryExpression
           {
               NodeType: ExpressionType.LessThan or ExpressionType.LessThanOrEqual
               or ExpressionType.GreaterThan or ExpressionType.GreaterThanOrEqual,
           } binary
           && (WidenedOperand(binary.Left) != null || WidenedOperand(binary.Right) != null);

    /// <summary>The refusal of a char ordering on <paramref name="backend"/>, which stores a char as text.</summary>
    public static NotSupportedException RefuseOrdering(Expression node, string backend)
        => new($"Cannot translate the ordering comparison of a char ({ExpressionText.Redacted(node)}) to {backend}: it stores a char as text, and "
               + "text is not ordered by character code there, so the rows would differ from C#'s. Compare chars with == or "
               + "!=, or a list's Contains; an ordering is answered by MongoDB and the in-memory and file stores (TASK-1025).");

    /// <summary>
    /// Throws <see cref="RefuseOrdering"/> for the first char ordering anywhere in <paramref name="filter"/>: for a
    /// translator that hands the expression to a driver's LINQ provider and so never sees each comparison itself.
    /// </summary>
    public static void RequireNoOrdering(Expression filter, string backend)
    {
        var finder = new OrderingFinder();
        finder.Visit(filter);
        if (finder.Found != null) throw RefuseOrdering(finder.Found, backend);
    }

    private sealed class OrderingFinder : ExpressionVisitor
    {
        public Expression? Found { get; private set; }

        public override Expression? Visit(Expression? node)
        {
            if (Found != null || node == null) return node;
            if (IsOrdering(node))
            {
                Found = node;
                return node;
            }
            return base.Visit(node);
        }
    }
}
