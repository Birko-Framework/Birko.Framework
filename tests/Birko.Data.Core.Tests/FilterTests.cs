using System;
using System.Collections.Generic;
using System.Linq;
using Birko.Data.Filters;
using Birko.Data.Models;
using FluentAssertions;
using Xunit;

namespace Birko.Data.Core.Tests;

public class FilterTests
{
    private sealed class TestModel : AbstractModel { }

    [Fact]
    public void ModelByGuid_matches_only_the_given_guid()
    {
        var target = Guid.NewGuid();
        var predicate = new ModelByGuid<TestModel>(target).Filter().Compile();

        predicate(new TestModel { Guid = target }).Should().BeTrue();
        predicate(new TestModel { Guid = Guid.NewGuid() }).Should().BeFalse();
    }

    [Fact]
    public void ModelsByGuid_matches_any_guid_in_the_set()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var filter = new ModelsByGuid<TestModel>(new[] { a, b }).Filter();
        filter.Should().NotBeNull();
        var predicate = filter!.Compile();

        predicate(new TestModel { Guid = a }).Should().BeTrue();
        predicate(new TestModel { Guid = b }).Should().BeTrue();
        predicate(new TestModel { Guid = Guid.NewGuid() }).Should().BeFalse();
        predicate(new TestModel { Guid = null }).Should().BeFalse();
    }

    [Fact]
    public void ModelsByGuid_refuses_null_guids()
    {
        // Inverted by TASK-189 (SH-L134): this used to pin the defect, a null set answering no filter, which a store
        // reads as every row.
        var act = () => new ModelsByGuid<TestModel>(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void ModelsByGuid_with_empty_set_matches_nothing()
    {
        var filter = new ModelsByGuid<TestModel>(Enumerable.Empty<Guid>()).Filter();
        filter.Should().NotBeNull();
        var predicate = filter!.Compile();

        predicate(new TestModel { Guid = Guid.NewGuid() }).Should().BeFalse();
    }
}
