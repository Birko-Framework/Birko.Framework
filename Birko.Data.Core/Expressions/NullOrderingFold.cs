using System;
using System.Linq.Expressions;

namespace Birko.Data.Expressions
{
    /// <summary>
    /// Folds a lifted ordering against null (<c>x.Score &gt; nul</c> with <c>nul</c> null) to the constant <c>false</c> C#
    /// defines it as, then reduces the boolean constants that leaves — for the backends that hand a filter to a translator
    /// whose own null semantics differ.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Why (TASK-867).</b> Measured live: RavenDB renders <c>Score &gt; null</c> as matching every non-null Score, so
    /// <c>Score &gt; nul || A &gt; 4</c> read and wrote the wrong rows; Cosmos DB's <c>Score &gt; null</c> is undefined and so
    /// is its NOT, so <c>!(Score &gt; nul) &amp;&amp; A &gt; 4</c> missed rows; Elasticsearch refused the shape. Folding before
    /// rendering hands every translator a tree with no null ordering in it, so none of them has to know what null means.
    /// </para>
    /// <para>
    /// <b>One producer.</b> <see cref="IsNullOrdering"/> is also what <see cref="PredicateScope"/> asks, so the destructive
    /// guard and the translators cannot disagree about which comparison is always false (TASK-865).
    /// </para>
    /// <para>
    /// <b>Run it after the guard, never before.</b> Folded, <c>!(x.Score &gt; nul)</c> is the constant <c>true</c>, which
    /// <see cref="PredicateScope.IsExplicitAllRows"/> reads as the documented all-rows synonym. The stores apply it in
    /// their <c>*Core</c> translation, after the public write has refused the filter.
    /// </para>
    /// <para>
    /// The fold reduces <c>&amp;&amp;</c>, <c>||</c>, <c>!</c> and a conditional whose TEST became constant, so a constant
    /// survives as the whole body (<see cref="MatchesNothing"/> renders a top-level <c>true</c> / <c>false</c>) and also
    /// inside what it does not reduce: an equality with another boolean (<c>(x.A &gt; 3) == False</c>) and a conditional's
    /// branch (<c>IIF(x.B, False, x.Flag)</c>). TASK-1015 measured every translator downstream of it on both: MongoDB,
    /// RavenDB, Cosmos DB and the in-memory stores answer as C# does, and Elasticsearch refuses the equality by name
    /// (<c>NullOrderingScopeContract</c>); none answers wrongly. This remark said a constant survived only as the whole body.
    /// </para>
    /// </remarks>
    public static class NullOrderingFold
    {
        /// <summary>
        /// Folds every null ordering in <paramref name="filter"/>. Returns <paramref name="filter"/> unchanged, by
        /// reference, when it holds none.
        /// </summary>
        public static Expression<Func<T, bool>>? Rewrite<T>(Expression<Func<T, bool>>? filter)
        {
            if (filter == null) return null;
            var body = Fold(filter.Body)!;
            return ReferenceEquals(body, filter.Body) ? filter : Expression.Lambda<Func<T, bool>>(body, filter.Parameters);
        }

        /// <summary>Folds every null ordering in <paramref name="body"/>; the same node when it holds none.</summary>
        public static Expression? Fold(Expression? body) => body == null ? null : new Folder().Visit(body);

        /// <summary>True when the filter's body is the constant <c>false</c>: it matches no entity.</summary>
        public static bool MatchesNothing(LambdaExpression? filter)
            => filter?.Body is ConstantExpression { Value: false };

        /// <summary>
        /// True when <paramref name="ordering"/> is a LIFTED <c>&lt;</c>, <c>&lt;=</c>, <c>&gt;</c> or <c>&gt;=</c> one of whose
        /// operands is null: the null constant, or a subtree that does not read the entity and evaluates to null
        /// (<c>x.Score &gt; nul</c>, <c>nul &lt; x.Score</c>, <c>x.Score &lt;= (int?)null</c>). C# defines such an ordering as
        /// <c>false</c>, a lifted user-defined operator included.
        /// </summary>
        /// <remarks>
        /// <c>==</c> / <c>!=</c> are not here: <c>x.Score == nul</c> is true of the null rows, an ordinary filter. Neither is
        /// an ordering that is not lifted — an operator declared on nullable operands decides for itself what null means.
        /// An operand that cannot be evaluated is not claimed null.
        /// </remarks>
        public static bool IsNullOrdering(BinaryExpression ordering)
        {
            if (ordering.NodeType is not (ExpressionType.LessThan or ExpressionType.LessThanOrEqual
                    or ExpressionType.GreaterThan or ExpressionType.GreaterThanOrEqual))
            {
                return false;
            }
            if (!ordering.IsLifted || ordering.IsLiftedToNull)
            {
                return false;
            }
            return IsNull(ordering.Left) || IsNull(ordering.Right);
        }

        /// <summary>
        /// TASK-1053 — a lifted ordering of two values read from the row (<c>x.A &gt; x.B</c>, <c>x.N &gt; x.B</c>) with each
        /// operand that can be null guarded: <c>x.A != null &amp;&amp; x.B != null &amp;&amp; x.A &gt; x.B</c>. That is what C# means
        /// by it (a lifted ordering with a null operand is false), stated so a backend whose own null semantics differ cannot
        /// get it wrong. Measured live before: MongoDB ranks null below every value, so <c>x.A &gt; x.B</c> matched the rows whose
        /// <c>B</c> is null (and <c>!(x.A &gt; x.B)</c> missed them), for nullable ints and chars alike; Cosmos DB's <c>&gt;=</c> /
        /// <c>&lt;=</c> matched a row where both are null. Null when <paramref name="ordering"/> is no such ordering. An ordering
        /// against a value is left alone: every backend answers it as C# does, and a guard on it would only add a term.
        /// An operand widened from a non-nullable type (<c>Convert(x.N, Int32?)</c>) is never null, so it gets no guard.
        /// </summary>
        private static Expression? GuardedRowOrdering(BinaryExpression ordering)
        {
            if (ordering.NodeType is not (ExpressionType.LessThan or ExpressionType.LessThanOrEqual
                    or ExpressionType.GreaterThan or ExpressionType.GreaterThanOrEqual))
            {
                return null;
            }
            if (!ordering.IsLifted || ordering.IsLiftedToNull) return null;
            if (!ReferencesParameter(ordering.Left) || !ReferencesParameter(ordering.Right)) return null;

            Expression result = ordering;
            foreach (var operand in new[] { ordering.Right, ordering.Left })
            {
                if (!CanBeNull(operand)) continue;
                var hasValue = Expression.NotEqual(operand, Expression.Constant(null, operand.Type));
                result = Expression.AndAlso(hasValue, result);
            }
            return ReferenceEquals(result, ordering) ? null : result;
        }

        /// <summary>A nullable operand that is not a non-nullable value widened to its nullable type.</summary>
        private static bool CanBeNull(Expression operand)
        {
            if (Nullable.GetUnderlyingType(operand.Type) == null) return false;
            var inner = operand;
            while (inner is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } convert)
            {
                if (Nullable.GetUnderlyingType(convert.Operand.Type) == null && convert.Operand.Type.IsValueType) return false;
                inner = convert.Operand;
            }
            return true;
        }

        private static bool IsNull(Expression operand)
        {
            var unwrapped = SpanContains.UnwrapConvert(operand);
            if (unwrapped is ConstantExpression constant) return constant.Value == null;
            if (unwrapped == null || ReferencesParameter(operand)) return false;
            try
            {
                var body = operand.Type.IsValueType ? Expression.Convert(operand, typeof(object)) : operand;
                return Expression.Lambda<Func<object?>>(body).Compile()() == null;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static bool ReferencesParameter(Expression expr)
        {
            var finder = new ParameterFinder();
            finder.Visit(expr);
            return finder.Found;
        }

        private sealed class ParameterFinder : ExpressionVisitor
        {
            public bool Found { get; private set; }

            public override Expression? Visit(Expression? node) => Found || node == null ? node : base.Visit(node);

            protected override Expression VisitParameter(ParameterExpression node)
            {
                Found = true;
                return node;
            }
        }

        private static bool IsBool(Expression e, out bool value)
        {
            if (e is ConstantExpression { Value: bool b })
            {
                value = b;
                return true;
            }
            value = false;
            return false;
        }

        private sealed class Folder : ExpressionVisitor
        {
            protected override Expression VisitBinary(BinaryExpression node)
            {
                if (IsNullOrdering(node)) return Expression.Constant(false);
                if (GuardedRowOrdering(node) is { } guarded) return guarded;

                var visited = base.VisitBinary(node);
                if (ReferenceEquals(visited, node) || visited is not BinaryExpression binary || binary.Type != typeof(bool))
                {
                    return visited;
                }

                var leftConst = IsBool(binary.Left, out var left);
                var rightConst = IsBool(binary.Right, out var right);
                switch (binary.NodeType)
                {
                    case ExpressionType.AndAlso:
                    case ExpressionType.And:
                        if ((leftConst && !left) || (rightConst && !right)) return Expression.Constant(false);
                        if (leftConst) return binary.Right;
                        if (rightConst) return binary.Left;
                        return binary;
                    case ExpressionType.OrElse:
                    case ExpressionType.Or:
                        if ((leftConst && left) || (rightConst && right)) return Expression.Constant(true);
                        if (leftConst) return binary.Right;
                        if (rightConst) return binary.Left;
                        return binary;
                    case ExpressionType.Equal when leftConst && rightConst:
                        return Expression.Constant(left == right);
                    case ExpressionType.NotEqual when leftConst && rightConst:
                    case ExpressionType.ExclusiveOr when leftConst && rightConst:
                        return Expression.Constant(left != right);
                    default:
                        return binary;
                }
            }

            protected override Expression VisitUnary(UnaryExpression node)
            {
                var visited = base.VisitUnary(node);
                if (!ReferenceEquals(visited, node)
                    && visited is UnaryExpression { NodeType: ExpressionType.Not } not
                    && not.Type == typeof(bool)
                    && IsBool(not.Operand, out var operand))
                {
                    return Expression.Constant(!operand);
                }
                return visited;
            }

            protected override Expression VisitConditional(ConditionalExpression node)
            {
                var visited = base.VisitConditional(node);
                if (!ReferenceEquals(visited, node) && visited is ConditionalExpression conditional && IsBool(conditional.Test, out var test))
                {
                    return test ? conditional.IfTrue : conditional.IfFalse;
                }
                return visited;
            }
        }
    }
}
