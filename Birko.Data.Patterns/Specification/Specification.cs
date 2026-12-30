using System;
using System.Linq.Expressions;

namespace Birko.Data.Patterns.Specification;

/// <summary>
/// Base class for specifications. Subclass this to define reusable business rules.
/// </summary>
/// <typeparam name="T">The type of entity to evaluate.</typeparam>
public abstract class Specification<T> : ISpecification<T>
{
    // SH-L271: volatile, so a thread that sees the cached delegate sees it whole.
    private volatile Func<T, bool>? _compiledExpression;

    /// <summary>
    /// Returns the LINQ expression for this specification.
    /// Subclasses must implement this to define their rule.
    /// </summary>
    public abstract Expression<Func<T, bool>> ToExpression();

    /// <inheritdoc />
    public virtual bool IsSatisfiedBy(T entity)
    {
        _compiledExpression ??= ToExpression().Compile();
        return _compiledExpression(entity);
    }

    /// <summary>
    /// Combines this specification with another using logical AND.
    /// </summary>
    /// <remarks>SH-L273: typed <see cref="Specification{T}"/>, so a composite composes further (<c>a.And(b).Or(c)</c>).</remarks>
    public Specification<T> And(ISpecification<T> other)
        => new AndSpecification<T>(this, other);

    /// <summary>
    /// Combines this specification with another using logical OR.
    /// </summary>
    public Specification<T> Or(ISpecification<T> other)
        => new OrSpecification<T>(this, other);

    /// <summary>
    /// Negates this specification.
    /// </summary>
    public Specification<T> Not()
        => new NotSpecification<T>(this);

    // SH-L272: a null operand is named, not a NullReferenceException from inside the operator.
    public static Specification<T> operator &(Specification<T> left, Specification<T> right)
        => (left ?? throw new ArgumentNullException(nameof(left))).And(right);

    public static Specification<T> operator |(Specification<T> left, Specification<T> right)
        => (left ?? throw new ArgumentNullException(nameof(left))).Or(right);

    public static Specification<T> operator !(Specification<T> spec)
        => (spec ?? throw new ArgumentNullException(nameof(spec))).Not();
}
