using System;
using Birko.Data.Models;
using Birko.Data.Stores;
using FluentAssertions;
using Xunit;

namespace Birko.Data.Tests.Stores;

/// <summary>TASK-1172 (the user's decision): a refusal message keeps the filter's shape and blanks its values, so a literal never reaches a log or an error response.</summary>
public class Task1172ComputedRefusalTests
{
    private sealed class Price : AbstractModel { public decimal Gross { get; set; } public decimal Net { get; set; } }

    [Fact]
    public void An_unsupported_computed_set_is_refused_without_its_literal()
    {
        var act = () => new PropertyUpdate<Price>().Compute(x => x.Net, x => x.Gross % 987654.321m);

        act.Should().Throw<ArgumentException>().Which.Message.Should().NotContain("987654").And.Contain("<value>");
    }
}
