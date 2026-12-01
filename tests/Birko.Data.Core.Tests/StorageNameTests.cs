using System.ComponentModel.DataAnnotations.Schema;
using Birko.Data.Models;
using FluentAssertions;
using Xunit;

namespace Birko.Data.Core.Tests;

/// <summary>
/// TASK-1024: the one producer of a type's collection, container or index name on MongoDB, Cosmos DB and Elasticsearch,
/// so a model carrying the BCL <c>[Table]</c> has one name on every backend, as on SQL.
/// </summary>
public class StorageNameTests
{
    [Table("oauth_clients")]
    private sealed class WithTable { }

    private sealed class Plain { }

    [Table("base_rows")]
    private class Base { }

    private sealed class Derived : Base { }

    [Fact]
    public void A_type_with_Table_is_named_by_it()
    {
        StorageName.Of(typeof(WithTable)).Should().Be("oauth_clients");
    }

    [Fact]
    public void A_type_without_it_keeps_its_class_name()
    {
        StorageName.Of(typeof(Plain)).Should().Be(nameof(Plain));
    }

    [Fact]
    public void A_derived_type_has_its_own_name_as_on_SQL()
    {
        // TableAttribute is AttributeUsage(Inherited = false): a derived type is a type of its own, as on SQL.
        StorageName.Of(typeof(Derived)).Should().Be(nameof(Derived));
    }

    [Table("Items", Schema = "inventory")]
    private sealed class InventoryItem { }

    [Table("Items", Schema = "catalog")]
    private sealed class CatalogItem { }

    [Fact]
    public void A_schema_is_part_of_the_name_so_two_schemas_never_share_a_collection()
    {
        // SQL keeps inventory.Items and catalog.Items apart; dropping the schema would put both types in one collection,
        // where a delete on one removes the other's documents (TASK-1024 review).
        StorageName.Of(typeof(InventoryItem)).Should().Be("inventory.Items");
        StorageName.Of(typeof(CatalogItem)).Should().Be("catalog.Items");
    }

    [Fact]
    public void A_null_type_is_an_argument_error()
    {
        var act = () => StorageName.Of(null!);
        act.Should().Throw<ArgumentNullException>();
    }
}
