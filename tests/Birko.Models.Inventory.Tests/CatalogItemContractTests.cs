using Birko.Models.Contracts;
using FluentAssertions;
using Xunit;
using StockItemVm = Birko.Models.Inventory.ViewModels.StockItem;

namespace Birko.Models.Inventory.Tests;

/// <summary>TASK-031: StockItem is an <see cref="ICatalogItem"/>; loading and copying carry every contract field.</summary>
public class CatalogItemContractTests
{
    [Fact]
    public void Loading_and_copying_a_stock_item_carry_every_catalog_item_field()
    {
        var item = new StockItem();
        item.LoadFrom(new StockItemVm { Code = "W-1", BarCode = "8580000000002", Name = "Screw", Description = "M4" });

        ICatalogItem loaded = item;
        loaded.Code.Should().Be("W-1");
        loaded.BarCode.Should().Be("8580000000002");
        loaded.Name.Should().Be("Screw");
        loaded.Description.Should().Be("M4");

        ICatalogItem copy = item.CopyTo(new StockItem());
        copy.Should().BeEquivalentTo(new { Code = "W-1", BarCode = "8580000000002", Name = "Screw", Description = "M4" });
    }
}
