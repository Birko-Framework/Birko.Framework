using System;
using System.Linq;
using Birko.Data.InfluxDB.Attributes;
using Birko.Data.InfluxDB.Stores;
using Birko.Data.Models;
using System.Threading.Tasks;
using FluentAssertions;
using Xunit;

namespace Birko.Data.InfluxDB.Tests;

/// <summary>
/// TASK-1180 (EPIC-026): a model opts into the InfluxDB opt-in layout with [InfluxTimestamp] (and [InfluxTag] for tags),
/// resolved once by <see cref="InfluxPointLayout.For"/>. A model with no declaration keeps the original layout; every
/// invalid declaration is refused by name rather than ignored.
/// </summary>
public class Task1180InfluxPointLayoutTests
{
    public enum Level { Low, High }

    public class Plain : AbstractModel { public string? Name { get; set; } public double Value { get; set; } }

    public class Reading : AbstractModel
    {
        [InfluxTimestamp] public DateTime At { get; set; }
        [InfluxTag] public string? Sensor { get; set; }
        [InfluxTag] public Level Level { get; set; }
        public double Value { get; set; }
    }

    public class TwoTimestamps : AbstractModel { [InfluxTimestamp] public DateTime A { get; set; } [InfluxTimestamp] public DateTime B { get; set; } }
    public class NullableTimestamp : AbstractModel { [InfluxTimestamp] public DateTime? At { get; set; } }
    public class StringTimestamp : AbstractModel { [InfluxTimestamp] public string? At { get; set; } }
    public class TagsWithoutTimestamp : AbstractModel { [InfluxTag] public string? Sensor { get; set; } }
    public class DoubleTag : AbstractModel { [InfluxTimestamp] public DateTime At { get; set; } [InfluxTag] public double Value { get; set; } }
    public class IdTag : AbstractModel { [InfluxTimestamp] public DateTime At { get; set; } [InfluxTag] public override Guid? Guid { get; set; } }

    [Fact]
    public void A_model_with_no_declaration_keeps_the_original_layout()
    {
        var layout = InfluxPointLayout.For(typeof(Plain));

        layout.PerEntitySeries.Should().BeTrue();
        layout.Timestamp.Should().BeNull();
        layout.Tags.Should().BeEmpty();
        layout.Fields.Select(p => p.Name).Should().BeEquivalentTo("Name", "Value");
    }

    [Fact]
    public void A_declared_model_resolves_its_timestamp_tags_and_fields_once()
    {
        var layout = InfluxPointLayout.For(typeof(Reading));

        layout.PerEntitySeries.Should().BeFalse();
        layout.Timestamp!.Name.Should().Be("At");
        layout.Tags.Select(p => p.Name).Should().Equal("Sensor", "Level");
        layout.Fields.Select(p => p.Name).Should().Equal("Value");
        InfluxPointLayout.For(typeof(Reading)).Should().BeSameAs(layout, "resolved once per type");
    }

    [Theory]
    [InlineData(typeof(TwoTimestamps), "one timestamp")]
    [InlineData(typeof(NullableTimestamp), "non-nullable DateTime")]
    [InlineData(typeof(StringTimestamp), "non-nullable DateTime")]
    [InlineData(typeof(TagsWithoutTimestamp), "no [InfluxTimestamp]")]
    [InlineData(typeof(DoubleTag), "a tag is a string")]
    [InlineData(typeof(IdTag), "on Guid")]
    public void An_invalid_declaration_is_refused_by_name(Type model, string reason)
    {
        var act = () => InfluxPointLayout.For(model);

        act.Should().Throw<InvalidOperationException>().Which.Message.Should().Contain(model.Name).And.Contain(reason);
    }

    /// <summary>Until EPIC-026 builds the layout, a declared model is refused by both stores, never handled in the old layout.</summary>
    [Fact]
    public async Task Both_stores_refuse_a_declared_model_until_the_layout_is_built()
    {
        var sync = () => new InfluxDBStore<Reading>().Init();
        sync.Should().Throw<NotSupportedException>().Which.Message.Should().Contain("Reading").And.Contain("EPIC-026");

        var async = () => new AsyncInfluxDBStore<Reading>().InitAsync();
        (await async.Should().ThrowAsync<NotSupportedException>()).Which.Message.Should().Contain("EPIC-026");
    }

    [Fact]
    public void A_store_refuses_an_invalid_declaration_by_name()
    {
        var act = () => new InfluxDBStore<DoubleTag>().Init();
        act.Should().Throw<InvalidOperationException>().Which.Message.Should().Contain("DoubleTag");
    }
}
