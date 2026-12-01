using System;
using System.ComponentModel.DataAnnotations.Schema;
using System.Threading.Tasks;
using Birko.Data.CosmosDB.Stores;
using Birko.Data.Models;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.CosmosDB.Tests;

/// <summary>
/// TASK-1024, live Cosmos DB: a type carrying the BCL <c>[Table]</c> is stored in the container of that name (as on SQL),
/// an explicit container name still wins, and a type without it keeps the class name. Gated like the other Cosmos suites.
/// </summary>
public sealed class Task1024TableNameLiveTests : IDisposable
{
    [Table("task1024_rows")]
    public sealed class TabledDoc : AbstractModel
    {
        public string? Name { get; set; }
    }

    public sealed class PlainDoc : AbstractModel
    {
        public string? Name { get; set; }
    }

    private readonly CosmosLive _live;
    public Task1024TableNameLiveTests(ITestOutputHelper output) => _live = new CosmosLive(output);
    public void Dispose() => _live.Dispose();

    [Fact]
    public async Task A_Table_type_lands_in_the_container_of_that_name_and_reads_back()
    {
        if (!_live.Ready()) return;
        var (conn, db, settings) = _live.Next();
        var store = new AsyncCosmosDBStore<TabledDoc>(conn, db, null, settings);

        var id = await store.CreateAsync(new TabledDoc { Name = "a" });

        store.Container!.Id.Should().Be("task1024_rows");
        (await store.ReadAsync(id))!.Name.Should().Be("a");
    }

    [Fact]
    public async Task The_sync_store_uses_the_same_name()
    {
        if (!_live.Ready()) return;
        var (conn, db, settings) = _live.Next();
        var store = new CosmosDBStore<TabledDoc>(conn, db, null, settings);

        store.Create(new TabledDoc { Name = "a" });

        store.Container!.Id.Should().Be("task1024_rows");
    }

    [Fact]
    public async Task An_explicit_container_name_still_wins()
    {
        if (!_live.Ready()) return;
        var (conn, db, settings) = _live.Next();
        var store = new AsyncCosmosDBStore<TabledDoc>(conn, db, "explicit_rows", settings);

        await store.CreateAsync(new TabledDoc { Name = "x" });

        store.Container!.Id.Should().Be("explicit_rows");
    }

    [Fact]
    public async Task A_type_without_Table_keeps_its_class_name()
    {
        if (!_live.Ready()) return;
        var (conn, db, settings) = _live.Next();
        var store = new AsyncCosmosDBStore<PlainDoc>(conn, db, null, settings);

        await store.CreateAsync(new PlainDoc { Name = "p" });

        store.Container!.Id.Should().Be(nameof(PlainDoc));
    }
}
