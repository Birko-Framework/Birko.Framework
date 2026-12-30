using System; using System.Collections.Generic; using System.Linq; using System.Threading; using System.Threading.Tasks; using FluentAssertions; using Xunit;
using Birko.Rules; using Birko.Validation.Fluent; using Birko.Validation.Integration; using Birko.Validation.Rules;
namespace Birko.Validation.Tests;
/// <summary>TASK-181: low spec-harvest findings in Birko.Validation.</summary>
public class Task181ValidationLowFindingsTests
{
    public class Person { public string? Email { get; set; } public string? Name { get; set; } public int Age { get; set; } }
    public class Other { }

    private sealed class EmailValidator : AbstractValidator<Person> { public EmailValidator() => RuleFor(p => p.Email).Email(); }
    private sealed class TenantValidator : AbstractValidator<Person>
    { public TenantValidator() => RuleFor(p => p.Name).Must((name, ctx) => ctx.Items.ContainsKey("tenant"), "no tenant"); }

    [Fact] // SH-L338
    public void Email_checks_a_whitespace_only_string_and_passes_an_empty_one()
    {
        new EmailValidator().Validate(new Person { Email = "   " }).IsValid.Should().BeFalse();
        new EmailValidator().Validate(new Person { Email = "" }).IsValid.Should().BeTrue();
    }

    [Fact] // SH-L339
    public void A_cross_property_rule_for_another_type_is_refused()
    {
        var rule = new CustomRule<Other>("X", _ => true);
        ((Action)(() => rule.IsValid(null, new ValidationContext(new Person())))).Should().Throw<InvalidOperationException>().WithMessage("*Other*Person*");
    }

    [Fact] // SH-L340
    public async Task ValidateAsync_observes_a_cancelled_token()
    {
        using var cts = new CancellationTokenSource(); cts.Cancel();
        await ((Func<Task>)(() => new EmailValidator().ValidateAsync(new Person(), cts.Token))).Should().ThrowAsync<OperationCanceledException>();
        var rules = new RuleBasedValidator<Person>("r");
        await ((Func<Task>)(() => rules.ValidateAsync(new Person(), cts.Token))).Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact] // SH-L341
    public void A_caller_built_context_reaches_the_rules()
    {
        var person = new Person { Name = "n" };
        new TenantValidator().Validate(person).IsValid.Should().BeFalse();
        var context = new ValidationContext<Person>(person);
        context.Items["tenant"] = "t1";
        new TenantValidator().ValidateWithContext(context).IsValid.Should().BeTrue();
    }

    private sealed class NamedRule : IValidationRule
    {
        public string PropertyName => "Other"; public string ErrorCode => "E"; public string ErrorMessage => "m";
        public bool IsValid(object? value, ValidationContext context) => false;
    }

    [Fact] // SH-L342
    public void A_rule_that_names_its_property_files_the_error_there()
    {
        var pr = new PropertyRule<Person>(p => p.Name);
        pr.AddRule(new NamedRule());
        var result = new ValidationResult();
        pr.Validate(new Person(), new ValidationContext<Person>(new Person()), result);
        result.Errors.Single().PropertyName.Should().Be("Other");
    }

    [Fact] // SH-L343
    public void A_matched_group_is_a_model_level_error()
    {
        var group = new RuleGroup(LogicOperator.And, new Rule("Age", ComparisonOperator.LessThan, 18), new Rule("Name", ComparisonOperator.IsNull, null)) { Name = "minor without a name" };
        var result = new RuleBasedValidator<Person>("r", null, group).Validate(new Person { Age = 5 });
        result.Errors.Single().PropertyName.Should().BeEmpty();
        result.ToDictionary().Keys.Should().Equal(string.Empty);
        result.Errors.Single().Message.Should().Be("minor without a name"); // its Name; a nameless group says "Rule violation (severity: …)"
    }

    [Fact] // SH-L344, SH-L345
    public void Null_arguments_are_refused_by_name()
    {
        ((Action)(() => new ValidationResult().Merge(null!))).Should().Throw<ArgumentNullException>().WithParameterName("other");
        ((Action)(() => new ValidationException(null!))).Should().Throw<ArgumentNullException>().WithParameterName("result");
        ((Action)(() => ValidationContext.For<string?>(null))).Should().Throw<ArgumentNullException>().WithParameterName("instance");
    }
}
