using System;
using System.Linq.Expressions;
using Birko.Data.Expressions;
using FluentAssertions;
using Xunit;

namespace Birko.Data.Core.Tests;

/// <summary>
/// TASK-448: what <c>Expression.ToString()</c> exposes, measured, because the rulebook stated it two ways. A RAW tree
/// renders a closure-captured local as a display-class field reference (its value is not rendered) and an inline literal
/// verbatim. A NORMALIZED tree renders the captured value, because funcletization has folded it to a constant. Any
/// message that interpolates a filter therefore carries inline literals always, and captured values once it has been
/// normalized.
/// </summary>
public class Task448ExpressionRenderingTests
{
    private sealed class V { public string Name { get; set; } = ""; }

    [Fact]
    public void A_raw_tree_renders_a_captured_local_as_a_field_reference_not_its_value()
    {
        var secret = "captured-secret-value";
        Expression<Func<V, bool>> filter = v => v.Name == secret;

        var rendered = filter.ToString();

        rendered.Should().NotContain("captured-secret-value");
        rendered.Should().Contain("DisplayClass").And.Contain(".secret");
    }

    [Fact]
    public void A_raw_tree_renders_an_inline_literal_verbatim()
    {
        Expression<Func<V, bool>> filter = v => v.Name == "inline-literal-value";

        filter.ToString().Should().Contain("\"inline-literal-value\"");
    }

    [Fact]
    public void A_normalized_tree_renders_the_captured_value()
    {
        var secret = "captured-secret-value";
        Expression<Func<V, bool>> filter = v => v.Name == secret;

        var normalized = ExpressionNormalizer.Normalize(filter)!;

        normalized.ToString().Should().Contain("captured-secret-value");
    }
}
