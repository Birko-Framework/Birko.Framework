using System;
using Birko.Data.SQL.Fields;
using FluentAssertions;
using Xunit;

namespace Birko.Models.Inventory.SQL.Tests;

/// <summary>
/// TASK-1037 — the Inventory models derive from the plain <c>AbstractLogModel</c>, so their <c>CreatedAt</c> / <c>UpdatedAt</c>
/// / <c>PrevUpdatedAt</c> were mapped as wall clocks on SQL and read back <c>Unspecified</c>. Each is marked
/// <c>[UtcTimestamps]</c> now, and the SQL loader maps the three as <c>[UtcField]</c> does. A model added to the domain
/// later belongs in this list. Pure reflection, no database.
/// </summary>
public class Task1037UtcTimestampTests
{
    [Theory]
        [InlineData(typeof(Birko.Models.Inventory.InventoryDocument))]
        [InlineData(typeof(Birko.Models.Inventory.InventoryDocumentLine))]
        [InlineData(typeof(Birko.Models.Inventory.StockBalance))]
        [InlineData(typeof(Birko.Models.Inventory.StockItem))]
        [InlineData(typeof(Birko.Models.Inventory.StockItemVariant))]
        [InlineData(typeof(Birko.Models.Inventory.StockMovement))]
        [InlineData(typeof(Birko.Models.Inventory.StorageLocation))]
    public void The_audit_times_are_instants(Type model)
    {
        Load(model, "CreatedAt").Should().BeOfType<UtcDateTimeField>();
        Load(model, "UpdatedAt").Should().BeOfType<UtcDateTimeField>();
        Load(model, "PrevUpdatedAt").Should().BeOfType<NullableUtcDateTimeField>();
    }

    private static AbstractField Load(Type model, string property)
        => Assert.Single(Birko.Data.SQL.DataBase.LoadField(model.GetProperty(property)!, model));
}
