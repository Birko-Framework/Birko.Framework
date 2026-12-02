using System;
using Birko.Data.Models;
using FluentAssertions;
using Xunit;

namespace Birko.Data.Tagging.Tests;

/// <summary>
/// TASK-1037 — <c>Tag</c> and <c>EntityTag</c> derive from the plain <c>AbstractLogModel</c> and Birko.Data.Tagging has no
/// SQL dependency, so their audit times are declared instants with the backend-neutral <see cref="UtcTimestampsAttribute"/>,
/// which the SQL loader maps as <c>[UtcField]</c> (that mapping is tested in Birko.Models.SQL.Tests).
/// </summary>
public class Task1037UtcTimestampTests
{
    [Theory]
    [InlineData(typeof(Tag))]
    [InlineData(typeof(EntityTag))]
    public void The_tagging_models_declare_their_audit_times_as_instants(Type model)
        => model.IsDefined(typeof(UtcTimestampsAttribute), inherit: true).Should().BeTrue();
}
