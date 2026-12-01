using System;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.MongoDB.Stores;
using FluentAssertions;
using MongoDB.Driver;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.MongoDB.Tests.Stores;

/// <summary>
/// TASK-1024, live MongoDB: a type carrying the BCL <c>[Table]</c> is stored in the collection of that name (as on SQL),
/// an explicit name still wins, and a type without it keeps the class name. Gated on <c>BIRKO_MONGO_HOST</c>.
/// </summary>
public sealed class Task1024TableNameLiveTests : IAsyncLifetime
{
    [Table("task1024_rows")]
    public sealed class TabledRow : AbstractModel
    {
        public string? Name { get; set; }
    }

    public sealed class PlainRow : AbstractModel
    {
        public string? Name { get; set; }
    }

    private readonly ITestOutputHelper _output;
    private readonly string _database = "birko_task1024_" + Guid.NewGuid().ToString("N");
    private static string? Host => Environment.GetEnvironmentVariable("BIRKO_MONGO_HOST");

    public Task1024TableNameLiveTests(ITestOutputHelper output) => _output = output;

    private bool Ready()
    {
        if (!string.IsNullOrWhiteSpace(Host)) return true;
        const string message = "SKIPPED: no live MongoDB. Set BIRKO_MONGO_HOST; set BIRKO_REQUIRE_LIVE to make its absence a failure.";
        _output.WriteLine(message);
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE")))
            throw new InvalidOperationException(message);
        return false;
    }

    private Settings Settings() => new(Host!, _database)
    {
        Port = int.TryParse(Environment.GetEnvironmentVariable("BIRKO_MONGO_PORT"), out var p) ? p : 27017,
    };

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        if (string.IsNullOrWhiteSpace(Host)) return;
        await new MongoClient($"mongodb://{Host}:{Settings().Port}").DropDatabaseAsync(_database);
    }

    private async Task<string[]> Collections()
    {
        var db = new MongoClient($"mongodb://{Host}:{Settings().Port}").GetDatabase(_database);
        return (await (await db.ListCollectionNamesAsync()).ToListAsync()).ToArray();
    }

    [Fact]
    public async Task A_Table_type_lands_in_the_collection_of_that_name_and_reads_back()
    {
        if (!Ready()) return;
        var store = new AsyncMongoDBStore<TabledRow>();
        store.SetSettings(Settings());

        var id = await store.CreateAsync(new TabledRow { Name = "a" });

        (await Collections()).Should().Contain("task1024_rows").And.NotContain(nameof(TabledRow));
        (await store.ReadAsync(id))!.Name.Should().Be("a");
        StorageName.Of(typeof(TabledRow)).Should().Be("task1024_rows");
    }

    [Fact]
    public async Task Destroy_drops_the_Table_named_collection()
    {
        if (!Ready()) return;
        var store = new AsyncMongoDBStore<TabledRow>();
        store.SetSettings(Settings());
        await store.CreateAsync(new TabledRow { Name = "a" });

        await store.DestroyAsync();

        (await Collections()).Should().NotContain("task1024_rows");
    }

    [Fact]
    public async Task An_explicit_collection_name_still_wins()
    {
        if (!Ready()) return;
        var client = new Birko.Data.MongoDB.MongoDBClient(Settings());

        await client.GetCollection<TabledRow>("explicit_rows").InsertOneAsync(new TabledRow { Guid = Guid.NewGuid(), Name = "x" });

        (await Collections()).Should().Contain("explicit_rows").And.NotContain("task1024_rows");
    }

    [Fact]
    public async Task A_type_without_Table_keeps_its_class_name()
    {
        if (!Ready()) return;
        var store = new AsyncMongoDBStore<PlainRow>();
        store.SetSettings(Settings());

        await store.CreateAsync(new PlainRow { Name = "p" });

        (await Collections()).Should().Contain(nameof(PlainRow));
    }
}
