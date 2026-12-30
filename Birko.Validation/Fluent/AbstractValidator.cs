using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;

namespace Birko.Validation.Fluent;

/// <summary>
/// Base class for building fluent validators.
/// Define rules in the constructor using RuleFor().
/// </summary>
/// <example>
/// public class DeviceValidator : AbstractValidator&lt;Device&gt;
/// {
///     public DeviceValidator()
///     {
///         RuleFor(x => x.Name).Required().MaxLength(100);
///         RuleFor(x => x.SerialNumber).Required().Matches(@"^[A-Z0-9-]+$");
///         RuleFor(x => x.Temperature).Range(-50, 150);
///     }
/// }
/// </example>
public abstract class AbstractValidator<T> : IValidator<T>
{
    private readonly List<PropertyRule<T>> _propertyRules = [];

    /// <summary>
    /// Starts a rule chain for the specified property.
    /// </summary>
    protected RuleBuilder<T, TProp> RuleFor<TProp>(Expression<Func<T, TProp>> expression)
    {
        // Wrap expression to return object? for PropertyRule
        var converted = Expression.Lambda<Func<T, object?>>(
            Expression.Convert(expression.Body, typeof(object)),
            expression.Parameters);

        var propertyRule = new PropertyRule<T>(converted);
        _propertyRules.Add(propertyRule);
        return new RuleBuilder<T, TProp>(propertyRule);
    }

    public ValidationResult Validate(T instance)
    {
        if (instance is null)
            throw new ArgumentNullException(nameof(instance));

        return ValidateWithContext(new ValidationContext<T>(instance));
    }

    /// <summary>
    /// TASK-181, SH-L341: validates with a context the caller built, so rules can read its <see cref="ValidationContext.Items"/>
    /// and <see cref="ValidationContext.DisplayName"/>; <see cref="Validate(T)"/> always built an empty one.
    /// </summary>
    public ValidationResult ValidateWithContext(ValidationContext<T> context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var instance = context.Instance;
        var result = new ValidationResult();

        foreach (var propertyRule in _propertyRules)
        {
            propertyRule.Validate(instance, context, result);
        }

        return result;
    }

    public Task<ValidationResult> ValidateAsync(T instance, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested(); // TASK-181, SH-L340: the token was accepted and never read
        return Task.FromResult(Validate(instance));
    }
}
