using System;
using System.Linq;
using System.Linq.Expressions;

namespace Birko.Data.MongoDB.Stores
{
    /// <summary>
    /// TASK-1159 (measured live): <c>string.Equals(column, value, OrdinalIgnoreCase)</c> (static or instance) is refused by name
    /// before the driver sees it. The MongoDB LINQ provider translates it by lower-casing, which folds ASCII only, so
    /// <c>Equals(x.Code, "café", OrdinalIgnoreCase)</c> read <c>café</c> but not <c>CAFÉ</c>: a silent wrong answer. The driver
    /// already refuses <c>StartsWith</c> / <c>Contains</c> / <c>EndsWith</c> with any comparison by name. MongoDB has no match
    /// that ignores case as C# does; <see cref="StringComparison.Ordinal"/> is an exact equality and passes.
    /// </summary>
    internal static class MongoStringComparison
    {
        public static TExpression? Checked<TExpression>(TExpression? filter) where TExpression : Expression
        {
            // TASK-915: a rule Like with an interior '%' (RuleLikePattern.Matches) as $regex over C#'s case classes (PCRE anchors).
            filter = Birko.Data.Text.LikePatternRegex.Rewrite(filter, "\\A", "\\z", "[\\s\\S]*");
            if (filter != null) new Guard().Visit(filter);
            return filter;
        }

        private sealed class Guard : ExpressionVisitor
        {
            protected override Expression VisitMethodCall(MethodCallExpression node)
            {
                if (node.Method.DeclaringType == typeof(string) && node.Method.Name == nameof(string.Equals)
                    && node.Arguments.LastOrDefault() is { } last && last.Type == typeof(StringComparison))
                {
                    var comparison = (StringComparison)Expression.Lambda(last).Compile().DynamicInvoke()!;
                    if (comparison != StringComparison.Ordinal)
                        throw new NotSupportedException(
                            $"Cannot translate String.Equals with StringComparison.{comparison} to a MongoDB query: the driver lower-cases "
                            + "ASCII only, so it would miss case variants C# matches (measured: \"café\" against \"CAFÉ\"). Use "
                            + "StringComparison.Ordinal, or compare in memory.");
                }
                return base.VisitMethodCall(node);
            }
        }
    }
}
