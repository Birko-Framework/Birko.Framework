using System;
using Birko.Data.SQL.Fields;
using FluentAssertions;
using Xunit;

namespace Birko.Models.Pricing.SQL.Tests;

/// <summary>
/// TASK-1037 — the Pricing models derive from the plain <c>AbstractLogModel</c>, so their <c>CreatedAt</c> / <c>UpdatedAt</c>
/// / <c>PrevUpdatedAt</c> were mapped as wall clocks on SQL and read back <c>Unspecified</c>. Each is marked
/// <c>[UtcTimestamps]</c> now, and the SQL loader maps the three as <c>[UtcField]</c> does. A model added to the domain
/// later belongs in this list. Pure reflection, no database.
/// </summary>
public class Task1037UtcTimestampTests
{
    [Theory]
        [InlineData(typeof(Birko.Models.Pricing.Currency))]
        [InlineData(typeof(Birko.Models.Pricing.CurrencyRate))]
        [InlineData(typeof(Birko.Models.Pricing.Discount))]
        [InlineData(typeof(Birko.Models.Pricing.PriceGroup))]
        [InlineData(typeof(Birko.Models.Pricing.PriceList))]
        [InlineData(typeof(Birko.Models.Pricing.PriceListEntry))]
        [InlineData(typeof(Birko.Models.Pricing.Tax))]
    public void The_audit_times_are_instants(Type model)
    {
        Load(model, "CreatedAt").Should().BeOfType<UtcDateTimeField>();
        Load(model, "UpdatedAt").Should().BeOfType<UtcDateTimeField>();
        Load(model, "PrevUpdatedAt").Should().BeOfType<NullableUtcDateTimeField>();
    }

    private static AbstractField Load(Type model, string property)
        => Assert.Single(Birko.Data.SQL.DataBase.LoadField(model.GetProperty(property)!, model));
}
