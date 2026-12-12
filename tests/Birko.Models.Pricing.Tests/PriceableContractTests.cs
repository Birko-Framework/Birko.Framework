using Birko.Models.Contracts;
using FluentAssertions;
using Xunit;
using PriceListEntryVm = Birko.Models.Pricing.ViewModels.PriceListEntry;

namespace Birko.Models.Pricing.Tests;

/// <summary>TASK-031: PriceListEntry is an <see cref="IPriceable"/>; loading carries net, gross and VAT, nulls included.</summary>
public class PriceableContractTests
{
    [Fact]
    public void Loading_a_price_list_entry_carries_every_priceable_field()
    {
        var entry = new PriceListEntry();
        entry.LoadFrom(new PriceListEntryVm { Price = 100m, PriceVAT = 120m, VAT = 20m });

        IPriceable priceable = entry;
        priceable.Price.Should().Be(100m);
        priceable.PriceVAT.Should().Be(120m);
        priceable.VAT.Should().Be(20m);
    }

    [Fact]
    public void An_unpriced_entry_stays_unpriced()
    {
        var entry = new PriceListEntry { Price = 5m };
        entry.LoadFrom(new PriceListEntryVm { Price = null, PriceVAT = null, VAT = null });

        IPriceable priceable = entry;
        priceable.Price.Should().BeNull();
        priceable.PriceVAT.Should().BeNull();
        priceable.VAT.Should().BeNull();
    }
}
