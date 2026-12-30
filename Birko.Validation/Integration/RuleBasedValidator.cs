using System.Threading;
using System.Threading.Tasks;
using Birko.Rules;

namespace Birko.Validation.Integration;

/// <summary>
/// Validates model instances using data-driven Birko.Rules.
/// Enables business users to define validation rules without code changes (e.g., loaded from DB/config).
/// </summary>
/// <typeparam name="T">The model type to validate.</typeparam>
public class RuleBasedValidator<T> : IValidator<T> where T : class
{
    private readonly RuleSet _ruleSet;
    private readonly IRuleEvaluator _evaluator;

    public RuleBasedValidator(RuleSet ruleSet, IRuleEvaluator? evaluator = null)
    {
        _ruleSet = ruleSet;
        _evaluator = evaluator ?? new RuleEvaluator();
    }

    public RuleBasedValidator(string name, IRuleEvaluator? evaluator = null, params IRule[] rules)
    {
        _ruleSet = new RuleSet(name, rules);
        _evaluator = evaluator ?? new RuleEvaluator();
    }

    public ValidationResult Validate(T instance)
    {
        var context = new ObjectRuleContext<T>(instance);
        var matches = _evaluator.Evaluate(_ruleSet, context);
        var result = new ValidationResult();

        foreach (var match in matches)
        {
            var (propertyName, errorCode, message) = ExtractError(match);
            result.AddError(propertyName, errorCode, message);
        }

        return result;
    }

    public Task<ValidationResult> ValidateAsync(T instance, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested(); // TASK-181, SH-L340
        return Task.FromResult(Validate(instance));
    }

    private static (string propertyName, string errorCode, string message) ExtractError(RuleResult match)
    {
        var propertyName = match.Rule switch
        {
            Rule leaf => leaf.Field,
            // TASK-181, SH-L343: a group spans fields, so its error is a model-level one, keyed by the empty string (as ASP.NET
            // keys model errors). It was the rule's name or "Unknown", which ToDictionary reported as if it were a property.
            _ => string.Empty
        };

        var errorCode = $"RULE_{match.Severity.ToString().ToUpperInvariant()}";

        var message = match.Rule.Description
            ?? match.Rule.Name
            ?? (propertyName.Length == 0
                ? $"Rule violation (severity: {match.Severity})"
                : $"Rule violation on '{propertyName}' (severity: {match.Severity})");

        return (propertyName, errorCode, message);
    }
}
