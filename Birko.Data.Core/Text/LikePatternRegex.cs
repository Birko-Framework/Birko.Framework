using System;
using System.Linq.Expressions;
using System.Text;
using System.Text.RegularExpressions;

namespace Birko.Data.Text
{
    /// <summary>
    /// TASK-915 phase 2 — a rule <c>Like</c> pattern with an interior <c>%</c> (compiled to <c>Birko.Rules.RuleLikePattern.Matches</c>)
    /// as a regular expression a document store runs exactly as C#'s <see cref="StringComparison.OrdinalIgnoreCase"/> matches:
    /// each literal character as the bracket class of its C# case variants (<see cref="OrdinalCaseClasses"/>, the producer SQL
    /// uses), every other character backslash-escaped, the literal runs joined by "any run, newlines included", anchored at the
    /// start / end unless the pattern starts / ends with <c>%</c>. Matched by name, so this project does not reference Birko.Rules.
    /// </summary>
    public static class LikePatternRegex
    {
        /// <summary>The full name of the type whose <c>Matches(string?, string)</c> is the compiled form.</summary>
        public const string PatternTypeName = "Birko.Rules.RuleLikePattern";

        /// <summary>Whether <paramref name="call"/> is <c>RuleLikePattern.Matches(value, pattern)</c>.</summary>
        public static bool IsPatternMatch(MethodCallExpression call)
            => call.Method.Name == "Matches" && call.Method.IsStatic && call.Method.DeclaringType?.FullName == PatternTypeName
               && call.Arguments.Count == 2;

        /// <summary>
        /// The regex of <paramref name="pattern"/>: <paramref name="start"/> / <paramref name="end"/> anchors (empty for an engine
        /// that anchors the whole term itself, Lucene), <paramref name="anyRun"/> for <c>%</c>.
        /// </summary>
        public static string Build(string pattern, string start, string end, string anyRun)
        {
            var segments = pattern.Split('%', StringSplitOptions.RemoveEmptyEntries);
            var sb = new StringBuilder();
            sb.Append(pattern.StartsWith('%') ? anyRun : start);
            for (var i = 0; i < segments.Length; i++)
            {
                if (i > 0) sb.Append(anyRun);
                foreach (var (text, variants) in OrdinalCaseClasses.Elements(segments[i]))
                {
                    if (variants == null) { sb.Append(Escape(text)); continue; }
                    sb.Append('[');
                    foreach (var variant in variants) sb.Append(Escape(variant));
                    sb.Append(']');
                }
            }
            if (segments.Length == 0 && !pattern.StartsWith('%')) sb.Append(anyRun);
            sb.Append(pattern.EndsWith('%') ? (segments.Length == 0 ? "" : anyRun) : end);
            return sb.ToString();
        }

        private static string Escape(string text)
        {
            var sb = new StringBuilder(text.Length * 2);
            foreach (var c in text)
            {
                if (!char.IsLetterOrDigit(c) && !char.IsSurrogate(c)) sb.Append('\\');
                sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>
        /// <paramref name="filter"/> with every <c>RuleLikePattern.Matches(value, "pattern")</c> replaced by
        /// <c>value != null &amp;&amp; Regex.IsMatch(value, regex)</c>, for a LINQ provider that translates <see cref="Regex.IsMatch(string, string)"/>
        /// (MongoDB's <c>$regex</c>, Cosmos DB's <c>RegexMatch</c>). A pattern that is not a constant is left for the provider to refuse.
        /// </summary>
        public static TExpression? Rewrite<TExpression>(TExpression? filter, string start, string end, string anyRun) where TExpression : Expression
            => Rewrite(filter, start, end, anyRun, (value, regex) => Expression.Call(IsMatch, value, Expression.Constant(regex)));

        /// <summary>
        /// As <see cref="Rewrite{TExpression}(TExpression, string, string, string)"/>, the match rendered by
        /// <paramref name="match"/> (the value and the regex) for a provider with its own regex call (Cosmos DB's <c>RegexMatch</c>).
        /// </summary>
        public static TExpression? Rewrite<TExpression>(TExpression? filter, string start, string end, string anyRun, Func<Expression, string, Expression> match)
            where TExpression : Expression
            => filter == null ? null : (TExpression)new Rewriter(start, end, anyRun, match).Visit(filter);

        private static readonly System.Reflection.MethodInfo IsMatch = typeof(Regex).GetMethod(nameof(Regex.IsMatch), new[] { typeof(string), typeof(string) })!;

        private sealed class Rewriter(string start, string end, string anyRun, Func<Expression, string, Expression> match) : ExpressionVisitor
        {

            protected override Expression VisitMethodCall(MethodCallExpression node)
            {
                if (!IsPatternMatch(node) || node.Arguments[1] is not ConstantExpression { Value: string pattern } || pattern.Length == 0)
                    return base.VisitMethodCall(node);
                var value = Visit(node.Arguments[0]);
                return Expression.AndAlso(
                    Expression.NotEqual(value, Expression.Constant(null, typeof(string))),
                    match(value, Build(pattern, start, end, anyRun)));
            }
        }
    }
}
