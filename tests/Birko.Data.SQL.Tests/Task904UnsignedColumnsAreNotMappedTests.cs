using System;
using Birko.Data.SQL.Attributes;
using FluentAssertions;
using Xunit;

namespace Birko.Data.SQL.Tests;

/// <summary>
/// TASK-904, closed by measurement: an unsigned value cannot reach SQL arithmetic, so TASK-890's MySQL overflow guard (which
/// wraps signed results only) has no unsigned case to cover. No field arm maps <c>uint</c>, <c>ulong</c>, <c>ushort</c> or
/// <c>byte</c>, so such a property fails at table load by name (SH-H037's no-silent-column rule), and an enum backed by
/// <c>uint</c> or <c>ulong</c> is refused (TASK-154). These pins fail if an unsigned mapping is ever added, which is when
/// TASK-890's guard must be extended to it.
/// </summary>
public class Task904UnsignedColumnsAreNotMappedTests
{
    public enum Wide : ulong { A = 1 }
    public enum Mid : uint { A = 1 }

    [Table("T904U")] public class WithUInt : Birko.Data.Models.AbstractModel { public uint Value { get; set; } }
    [Table("T904UL")] public class WithULong : Birko.Data.Models.AbstractModel { public ulong Value { get; set; } }
    [Table("T904US")] public class WithUShort : Birko.Data.Models.AbstractModel { public ushort Value { get; set; } }
    [Table("T904B")] public class WithByte : Birko.Data.Models.AbstractModel { public byte Value { get; set; } }
    [Table("T904EW")] public class WithWideEnum : Birko.Data.Models.AbstractModel { public Wide Value { get; set; } }
    [Table("T904EM")] public class WithMidEnum : Birko.Data.Models.AbstractModel { public Mid Value { get; set; } }

    [Theory]
    [InlineData(typeof(WithUInt))]
    [InlineData(typeof(WithULong))]
    [InlineData(typeof(WithUShort))]
    [InlineData(typeof(WithByte))]
    [InlineData(typeof(WithWideEnum))]
    [InlineData(typeof(WithMidEnum))]
    public void An_unsigned_property_is_refused_at_table_load(Type entity)
        => FluentActions.Invoking(() => Birko.Data.SQL.DataBase.LoadTable(entity))
            .Should().Throw<Exception>().Where(e => e.ToString().Contains("Value"));
}
