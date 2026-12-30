using System.Text.RegularExpressions;

namespace Birko.Validation.Rules;

/// <summary>
/// Validates that a string value is a valid email address format.
/// </summary>
public partial class EmailRule : IValidationRule
{
    private static readonly Regex EmailRegex = CreateEmailRegex();

    public string PropertyName { get; }
    public string ErrorCode => "INVALID_EMAIL";
    public string ErrorMessage { get; }

    public EmailRule(string propertyName, string? errorMessage = null)
    {
        PropertyName = propertyName;
        ErrorMessage = errorMessage ?? $"'{propertyName}' is not a valid email address.";
    }

    public bool IsValid(object? value, ValidationContext context)
    {
        if (value is null) return true; // Use RequiredRule for null checks
        if (value is not string s) return false;
        // TASK-181, SH-L338: an empty string is Required's business; a whitespace-only one is checked, as RegexRule checks it.
        if (string.IsNullOrEmpty(s)) return true;
        return EmailRegex.IsMatch(s);
    }

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled | RegexOptions.IgnoreCase)]
    private static partial Regex CreateEmailRegex();
}
