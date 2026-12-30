using System;
using System.Linq.Expressions;
using Birko.Data.Expressions;

namespace Birko.Data.Patterns.Specification;

/// <summary>
/// Combines two specifications with logical OR.
/// At least one specification must be satisfied for the result to be true.
/// </summary>
/// <typeparam name="T">The type of entity to evaluate.</typeparam>
public sealed class OrSpecification<T> : Specification<T>
{
    private readonly ISpecification<T> _left;
    private readonly ISpecification<T> _right;

    public OrSpecification(ISpecification<T> left, ISpecification<T> right)
    {
        _left = left ?? throw new ArgumentNullException(nameof(left));
        _right = right ?? throw new ArgumentNullException(nameof(right));
    }

    /// <summary>
    /// SH-M298 (TASK-171): through the operands' own IsSatisfiedBy, not by compiling the combined expression, so a
    /// RuleSpecification inside a composite keeps its evaluator.
    /// </summary>
    public override bool IsSatisfiedBy(T entity) => _left.IsSatisfiedBy(entity) || _right.IsSatisfiedBy(entity);

    public override Expression<Func<T, bool>> ToExpression()
    {
        // SH-L274: an operand whose ToExpression() returns null is refused. OrElse takes a nullable left and returns the right
        // alone for it, so the composite quietly lost a conjunct and a filtered write widened.
        var left = _left.ToExpression() ?? throw new InvalidOperationException($"{_left.GetType().Name}.ToExpression() returned null.");
        var right = _right.ToExpression() ?? throw new InvalidOperationException($"{_right.GetType().Name}.ToExpression() returned null.");
        return ExpressionParameterReplacer.OrElse(left, right);
    }
}
