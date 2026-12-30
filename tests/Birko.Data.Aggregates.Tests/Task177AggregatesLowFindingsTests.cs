using System;
using System.Collections.Generic;
using System.Linq;
using Birko.Data.Aggregates.Core;
using Birko.Data.Aggregates.Mapping;
using Birko.Data.Aggregates.Tests.TestResources;
using Birko.Data.Models;
using FluentAssertions;
using Xunit;

namespace Birko.Data.Aggregates.Tests;

/// <summary>TASK-177: SH-L073 to L076 (verdicts in SPEC-HARVEST-FINDINGS-2026-07-30.md).</summary>
public class Task177AggregatesLowFindingsTests
{
    private static readonly Guid Root = Guid.NewGuid();

    private sealed class NullProvider : IRelatedDataProvider
    {
        public int Calls;
        public IEnumerable<AbstractModel> GetRelated(Guid parentGuid, RelationshipDescriptor relationship) { Calls++; return null!; }
        public IEnumerable<AbstractModel> GetRelatedViaJunction(Guid parentGuid, RelationshipDescriptor relationship) { Calls++; return Array.Empty<AbstractModel>(); }
    }

    private sealed class JunctionOnOne : AggregateDefinition<Product>
    {
        public JunctionOnOne() => HasOne(p => p.DefaultImage).Through<ProductCategory>(j => j.ProductGuid, j => j.CategoryGuid);
    }

    [Fact] // SH-L073
    public void A_junction_on_a_HasOne_is_refused()
        => ((Action)(() => new JunctionOnOne())).Should().Throw<InvalidOperationException>().WithMessage("*DefaultImage*HasOne*");

    [Fact] // SH-L074
    public void A_null_from_the_provider_is_refused_by_name()
    {
        var mapper = new AggregateMapper<Product>(new ProductAggregate());
        ((Action)(() => mapper.Flatten(new Product { Guid = Root }, new NullProvider())))
            .Should().Throw<InvalidOperationException>().WithMessage("*returned null*");
    }

    [Fact] // SH-L076
    public void A_one_to_one_with_two_children_is_refused()
    {
        var provider = new InMemoryRelatedDataProvider();
        provider.SetDirectRelated(Root, "DefaultImage", new Image[] { new() { Guid = Guid.NewGuid(), ProductGuid = Root }, new() { Guid = Guid.NewGuid(), ProductGuid = Root } });
        var mapper = new AggregateMapper<Product>(new ProductAggregate());
        ((Action)(() => mapper.Flatten(new Product { Guid = Root }, provider)))
            .Should().Throw<InvalidOperationException>().WithMessage("*DefaultImage*one-to-one*2 children*");
    }

    [Fact] // SH-L075
    public void FlattenMany_reads_once_however_often_it_is_enumerated()
    {
        var provider = new CountingProvider();
        var mapper = new AggregateMapper<Product>(new ProductAggregate());
        var many = mapper.FlattenMany(new[] { new Product { Guid = Root } }, provider);
        var callsAfterFlatten = provider.Calls;
        callsAfterFlatten.Should().BeGreaterThan(0, "the read happens at the call");
        _ = many.Count(); _ = many.Count();
        provider.Calls.Should().Be(callsAfterFlatten);
    }

    private sealed class CountingProvider : IRelatedDataProvider
    {
        public int Calls;
        public IEnumerable<AbstractModel> GetRelated(Guid parentGuid, RelationshipDescriptor relationship) { Calls++; return Array.Empty<AbstractModel>(); }
        public IEnumerable<AbstractModel> GetRelatedViaJunction(Guid parentGuid, RelationshipDescriptor relationship) { Calls++; return Array.Empty<AbstractModel>(); }
    }
}
