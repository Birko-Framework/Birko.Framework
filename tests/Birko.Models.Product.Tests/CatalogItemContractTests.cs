using Birko.Models.Contracts;
using FluentAssertions;
using Xunit;
using ProductModel = Birko.Models.Product.Product;
using ProductVm = Birko.Models.Product.ViewModels.Product;

namespace Birko.Models.Product.Tests;

/// <summary>
/// TASK-031: Product is an <see cref="ICatalogItem"/>. Its catalogue code is the SKU, so the contract's Code and the
/// model's SKUCode are one value, and loading from the view model carries every contract field.
/// </summary>
public class CatalogItemContractTests
{
    [Fact]
    public void Product_is_a_catalog_item_whose_code_is_the_SKU()
    {
        var product = new ProductModel();
        ICatalogItem item = product;

        item.Code = "SKU-1";
        product.SKUCode.Should().Be("SKU-1");

        product.SKUCode = "SKU-2";
        item.Code.Should().Be("SKU-2");
    }

    [Fact]
    public void Loading_a_product_carries_every_catalog_item_field()
    {
        var vm = new ProductVm { SKUCode = "SKU-9", BarCode = "8580000000001", Name = "Chair", Description = "Oak" };
        var product = new ProductModel();
        product.LoadFrom(vm);

        ICatalogItem item = product;
        item.Code.Should().Be("SKU-9");
        item.BarCode.Should().Be("8580000000001");
        item.Name.Should().Be("Chair");
        item.Description.Should().Be("Oak");
    }
}
