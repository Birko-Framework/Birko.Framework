using System;
using System.Linq.Expressions;
using Birko.Data.Expressions;
using FluentAssertions;
using Xunit;

namespace Birko.Data.Core.Tests;

/// <summary>
/// TASK-1172 (the user's decision): refusal messages keep a filter's shape and blank its values. A rendered tree carries
/// inline literals always and captured values once normalized (Task448ExpressionRenderingTests); Redacted carries neither.
/// </summary>
public class Task1172ExpressionTextTests
{
    private sealed class V { public string Name { get; set; } = ""; public int Count { get; set; } }

    [Fact]
    public void An_inline_literal_is_blanked_and_the_shape_kept()
    {
        Expression<Func<V, bool>> filter = v => v.Name == "inline-secret" && v.Count > 41;

        var text = ExpressionText.Redacted(filter);

        text.Should().NotContain("inline-secret").And.NotContain("41");
        text.Should().Contain("v.Name").And.Contain("v.Count").And.Contain(ExpressionText.Placeholder);
    }

    [Fact]
    public void A_captured_value_is_blanked_after_normalization()
    {
        var secret = "captured-secret";
        Expression<Func<V, bool>> filter = v => v.Name == secret;

        var text = ExpressionText.Redacted(ExpressionNormalizer.Normalize(filter));

        text.Should().NotContain("captured-secret").And.Contain(ExpressionText.Placeholder);
    }

    [Fact]
    public void A_raw_capture_renders_its_member_name_not_its_closure()
    {
        var secret = "captured-secret";
        Expression<Func<V, bool>> filter = v => v.Name == secret;

        var text = ExpressionText.Redacted(filter);

        text.Should().NotContain("captured-secret").And.Contain(".secret");
    }

    [Fact]
    public void Null_stays_null()
    {
        Expression<Func<V, bool>> filter = v => v.Name == null;
        ExpressionText.Redacted(filter).Should().Contain("null");
        ExpressionText.Redacted(null).Should().Be("null");
    }
}
