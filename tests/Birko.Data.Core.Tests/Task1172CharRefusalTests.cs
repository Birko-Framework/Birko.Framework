using System;
using System.Linq.Expressions;
using Birko.Data.Expressions;
using FluentAssertions;
using Xunit;

namespace Birko.Data.Core.Tests;

/// <summary>TASK-1172 (the user's decision): a refusal message keeps the filter's shape and blanks its values, so a literal never reaches a log or an error response.</summary>
public class Task1172CharRefusalTests
{
    private sealed class R { public char Code { get; set; } }

    [Fact]
    public void The_char_ordering_refusal_carries_no_literal()
    {
        Expression<Func<R, bool>> filter = r => r.Code > 'Q';

        CharComparison.RefuseOrdering(filter.Body, "SQL").Message.Should().NotContain("'Q'").And.NotContain("Q)").And.Contain("<value>");
    }
}
