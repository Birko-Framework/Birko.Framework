using System;
using Birko.Data.Models;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.Fields;
using Birko.Models.SQL.Mapping;
using FluentAssertions;
using Xunit;

namespace Birko.Models.SQL.Tests;

/// <summary>
/// TASK-1037 — two ways to map a <c>DateTime</c> as an instant without a SQL attribute on the model, both reaching the
/// field <c>[UtcField]</c> gives (<see cref="UtcDateTimeField"/>): the backend-neutral <see cref="UtcTimestampsAttribute"/>
/// on a model, for its audit times, and a fluent <c>IsUtc()</c>, for any <c>DateTime</c> a mapping names. The Users,
/// Tagging, Customers, Inventory, Pricing and Product models derive from the plain <see cref="AbstractLogModel"/>, so their
/// audit times were wall clocks. Each test owns its model types: the registrations are process-wide, keyed by type. Pure
/// reflection, no database.
/// </summary>
public class Task1037UtcTimestampTests
{
    [UtcTimestamps, Birko.Data.SQL.Attributes.Table("t1037_marked")]
    public class MarkedLog : AbstractLogModel { public string Label { get; set; } = ""; }

    [Birko.Data.SQL.Attributes.Table("t1037_derived")]
    public class DerivedFromMarked : MarkedLog { }

    [Birko.Data.SQL.Attributes.Table("t1037_plain")]
    public class PlainLog : AbstractLogModel { public DateTime NoticeDate { get; set; } }

    public class FluentRow
    {
        [PrimaryField, NamedField] public Guid? Guid { get; set; }
        public DateTime ObservedAt { get; set; }
        public DateTime? SeenAt { get; set; }
        public DateTime NoticeDate { get; set; }
    }

    public class RefusedRow
    {
        [PrimaryField, NamedField] public Guid? Guid { get; set; }
        public string Label { get; set; } = "";
    }

    public class IgnoredRow
    {
        [PrimaryField, NamedField] public Guid? Guid { get; set; }
        [IgnoreField] public DateTime Computed { get; set; }
    }

    private sealed class FluentMap : IModelMapping<FluentRow>
    {
        public void Configure(ModelMap<FluentRow> map)
        {
            map.ToTable("test_t1037_fluent");
            map.Property(x => x.ObservedAt).IsUtc();
            map.Property(x => x.SeenAt).IsUtc();
        }
    }

    private sealed class RefusedMap : IModelMapping<RefusedRow>
    {
        public void Configure(ModelMap<RefusedRow> map) => map.Property(x => x.Label).IsUtc();
    }

    private sealed class IgnoredMap : IModelMapping<IgnoredRow>
    {
        public void Configure(ModelMap<IgnoredRow> map) => map.Property(x => x.Computed).IsUtc();
    }

    private static AbstractField Field(Type type, string property)
        => Birko.Data.SQL.DataBase.LoadTable(type).GetFieldByPropertyName(property)!;

    [Theory]
    [InlineData(typeof(MarkedLog))]
    [InlineData(typeof(DerivedFromMarked))]
    public void A_marked_model_maps_its_audit_times_as_instants(Type model)
    {
        Field(model, nameof(AbstractLogModel.CreatedAt)).Should().BeOfType<UtcDateTimeField>();
        Field(model, nameof(AbstractLogModel.UpdatedAt)).Should().BeOfType<UtcDateTimeField>();
        Field(model, nameof(AbstractLogModel.PrevUpdatedAt)).Should().BeOfType<NullableUtcDateTimeField>();
    }

    [Fact]
    public void An_unmarked_plain_log_model_keeps_wall_clocks()
    {
        Field(typeof(PlainLog), nameof(AbstractLogModel.CreatedAt)).Should().BeOfType<DateTimeField>(
            "a consumer's own model changes column type only when the consumer marks it");
        Field(typeof(PlainLog), nameof(PlainLog.NoticeDate)).Should().BeOfType<DateTimeField>();
    }

    [Fact]
    public void The_marker_reaches_only_the_audit_times()
    {
        Field(typeof(MarkedLog), nameof(MarkedLog.Label)).Should().NotBeAssignableTo<UtcDateTimeField>();
    }

    [Fact]
    public void A_fluent_IsUtc_maps_a_DateTime_and_a_nullable_one_as_instants_and_leaves_the_rest()
    {
        var registry = new ModelMapRegistry();
        registry.Register(new FluentMap());

        registry.ApplyToDatabase();

        Field(typeof(FluentRow), nameof(FluentRow.ObservedAt)).Should().BeOfType<UtcDateTimeField>();
        Field(typeof(FluentRow), nameof(FluentRow.SeenAt)).Should().BeOfType<NullableUtcDateTimeField>();
        Field(typeof(FluentRow), nameof(FluentRow.NoticeDate)).Should().BeOfType<DateTimeField>();
    }

    [Fact]
    public void A_fluent_IsUtc_on_a_property_that_is_not_a_DateTime_is_refused()
    {
        var registry = new ModelMapRegistry();
        registry.Register(new RefusedMap());

        var act = () => registry.ApplyToDatabase();

        act.Should().Throw<InvalidOperationException>().WithMessage("IsUtc on RefusedRow.Label, a String*DateTime*");
    }

    [Fact]
    public void A_fluent_IsUtc_on_a_property_that_is_no_column_is_refused()
    {
        var registry = new ModelMapRegistry();
        registry.Register(new IgnoredMap());

        var act = () => registry.ApplyToDatabase();

        act.Should().Throw<InvalidOperationException>().WithMessage("*not a column*");
    }

    [Fact]
    public void RegisterUtc_false_removes_the_registration()
    {
        Birko.Data.SQL.DataBase.RegisterUtc(typeof(Unregistered), nameof(Unregistered.At), true);
        Field(typeof(Unregistered), nameof(Unregistered.At)).Should().BeOfType<UtcDateTimeField>();

        Birko.Data.SQL.DataBase.RegisterUtc(typeof(Unregistered), nameof(Unregistered.At), false);

        Field(typeof(Unregistered), nameof(Unregistered.At)).Should().BeOfType<DateTimeField>();
    }

    [Birko.Data.SQL.Attributes.Table("t1037_unregistered")]
    public class Unregistered
    {
        [PrimaryField, NamedField] public Guid? Guid { get; set; }
        public DateTime At { get; set; }
    }
}
