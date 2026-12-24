using System;
using Birko.Data.Models;
using Birko.Data.Views;
using FluentAssertions;
using Xunit;

namespace Birko.Data.Views.Tests;

/// <summary>
/// TASK-1137: a built <see cref="ViewDefinition"/> does not change when its builder is used again. <c>Build()</c> wrapped
/// the builder's own field, join, aggregate and group-by lists in <c>AsReadOnly()</c>, so a later <c>Select</c> on the
/// builder added a field to a definition already handed out, without validation.
/// </summary>
public class Task1137ViewDefinitionImmutableTests
{
    public class Order : AbstractModel
    {
        public string Region { get; set; } = "";
        public int Qty { get; set; }
    }

    public class Customer : AbstractModel
    {
        public string Name { get; set; } = "";
    }

    public class RegionView
    {
        public string Region { get; set; } = "";
        public int Total { get; set; }
        public string Extra { get; set; } = "";
    }

    [Fact]
    public void Using_the_builder_after_Build_leaves_the_built_definition_as_it_was()
    {
        var builder = new ViewDefinitionBuilder<RegionView>()
            .From<Order>()
            .GroupBy<Order, string>(o => o.Region)
            .Select<Order, string>(o => o.Region, v => v.Region)
            .Sum<Order, int>(o => o.Qty, v => v.Total);
        var built = builder.Build();

        builder.Select<Order, string>(o => o.Region, v => v.Extra)
            .GroupBy<Order, int>(o => o.Qty)
            .Count<Order>(v => v.Total)
            .Join<Order, Customer, Guid?>(o => o.Guid, c => c.Guid);

        built.Fields.Should().HaveCount(1);
        built.GroupBy.Should().HaveCount(1);
        built.Aggregates.Should().HaveCount(1);
        built.Joins.Should().BeEmpty();
    }
}
