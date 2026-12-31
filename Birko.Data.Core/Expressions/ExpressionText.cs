using System.Linq.Expressions;

namespace Birko.Data.Expressions
{
    /// <summary>
    /// TASK-1172 (the user's decision): the one way a refusal message renders an expression. It keeps the shape a developer
    /// needs and replaces every value with <c>&lt;value&gt;</c>, because a rendered tree carries inline literals always, and
    /// closure-captured values once it has been normalized (measured: <c>Task448ExpressionRenderingTests</c>). Such messages
    /// travel into logs and error responses.
    /// </summary>
    public static class ExpressionText
    {
        /// <summary>The placeholder a value renders as.</summary>
        public const string Placeholder = "<value>";

        /// <summary>
        /// <paramref name="expression"/> rendered with each non-null constant as <see cref="Placeholder"/>:
        /// <c>v => (v.Name == "secret")</c> renders <c>v => (v.Name == &lt;value&gt;)</c>, and a raw closure capture
        /// <c>&lt;value&gt;.secret</c>. A null constant still renders <c>null</c>, which carries no data. Null renders "null".
        /// </summary>
        public static string Redacted(Expression? expression)
            => expression == null ? "null" : new Redactor().Visit(expression)!.ToString();

        private sealed class Redactor : ExpressionVisitor
        {
            // A parameter of the constant's own type renders as its name and keeps every enclosing node valid.
            protected override Expression VisitConstant(ConstantExpression node)
                => node.Value == null ? node : Expression.Parameter(node.Type, Placeholder);
        }
    }
}
