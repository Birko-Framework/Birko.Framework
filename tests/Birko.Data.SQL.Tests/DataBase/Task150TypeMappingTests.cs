using System;
using System.Data;
using System.Linq;
using Birko.Data.Models;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.Fields;
using FluentAssertions;
using Xunit;

namespace Birko.Data.SQL.Tests.DataBase
{
    /// <summary>
    /// TASK-150 — the dispatch arms: <c>TimeSpan</c> / <c>TimeSpan?</c> map to BIGINT ticks (the user's decision), <c>char?</c>
    /// to a one-character column, and <c>DateTimeOffset</c> stays unmapped (the user's decision) and is refused at table
    /// load naming the opt-out. The round trips and filters are the live <c>TimeSpanCharContract</c> on the four providers.
    /// </summary>
    public class Task150TypeMappingTests
    {
        [Table("T150Mapped")]
        public class MappedModel : AbstractModel
        {
            public TimeSpan Span { get; set; }
            public TimeSpan? OptSpan { get; set; }
            public char? Initial { get; set; }
            public char Letter { get; set; }
        }

        [Table("T150Offset")]
        public class OffsetModel : AbstractModel
        {
            public DateTimeOffset At { get; set; }
        }

        [Table("T150OffsetOptOut")]
        public class OffsetOptOutModel : AbstractModel
        {
            [System.ComponentModel.DataAnnotations.Schema.NotMapped]
            public DateTimeOffset At { get; set; }
        }

        private static AbstractField FieldFor(string property)
            => Birko.Data.SQL.DataBase.LoadTable(typeof(MappedModel)).Fields.Values.Single(f => f.Property?.Name == property);

        [Theory]
        [InlineData(nameof(MappedModel.Span), typeof(TimeSpanField), DbType.Int64, true)]
        [InlineData(nameof(MappedModel.OptSpan), typeof(NullableTimeSpanField), DbType.Int64, false)]
        [InlineData(nameof(MappedModel.Initial), typeof(CharField), DbType.String, false)]
        public void The_type_maps_to_its_field(string property, Type fieldType, DbType dbType, bool notNull)
        {
            var field = FieldFor(property);
            field.Should().BeOfType(fieldType);
            field.Type.Should().Be(dbType);
            field.IsNotNull.Should().Be(notNull);
        }

        [Fact]
        public void A_TimeSpan_is_stored_as_its_ticks()
        {
            FieldFor(nameof(MappedModel.Span)).ToStoredValue(TimeSpan.FromTicks(-42)).Should().Be(-42L);
            FieldFor(nameof(MappedModel.OptSpan)).ToStoredValue(null).Should().BeNull();
            FieldFor(nameof(MappedModel.Span)).DefaultStoredValue.Should().Be(0L, "a NOT NULL column back-fills TimeSpan.Zero");
        }

        [Fact]
        public void A_DateTimeOffset_is_refused_at_table_load_naming_the_opt_out()
        {
            var act = () => Birko.Data.SQL.DataBase.LoadTable(typeof(OffsetModel));
            act.Should().Throw<Birko.Data.Exceptions.FieldAttributeException>()
                .WithMessage("*OffsetModel.At*DateTimeOffset*NotMapped*");
        }

        [Fact]
        public void A_NotMapped_DateTimeOffset_is_left_out()
            => Birko.Data.SQL.DataBase.LoadTable(typeof(OffsetOptOutModel)).Fields.Values
                .Should().NotContain(f => f.Property != null && f.Property.Name == nameof(OffsetOptOutModel.At));
    }
}
