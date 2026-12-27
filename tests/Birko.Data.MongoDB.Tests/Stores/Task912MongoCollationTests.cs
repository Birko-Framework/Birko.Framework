using System;
using System.Linq;
using System.Threading.Tasks;
using Birko.Data.MongoDB.Stores;
using Birko.Data.Stores;
using FluentAssertions;
using MongoDB.Driver;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.MongoDB.Tests.Stores;

public class T912CollatedDoc : Birko.Data.MongoDB.Models.MongoDBModel
{
    public string? Code { get; set; }
    public int Hits { get; set; }
}

/// <summary>
/// TASK-912: on a collection created with a case-insensitive default collation (strength 2), the store's reads, counts and
/// filtered writes compare as C# does (<see cref="Collation.Simple"/>), as its aggregates already did (TASK-909). Measured
/// before: <c>== "zebra"</c> followed the collection's collation and matched <c>Zebra</c> too.
/// </summary>
public sealed class Task912MongoCollationTests : IDisposable
{
    private readonly MongoLive _live;
    public Task912MongoCollationTests(ITestOutputHelper output) => _live = new MongoLive(output);
    public void Dispose() => _live.Dispose();

    private async Task<(AsyncMongoDBStore<T912CollatedDoc> Async, MongoDBStore<T912CollatedDoc> Sync)> Seed()
    {
        var settings = _live.NewSettings();
        var client = new MongoClient($"mongodb://{settings.Location}:27017");
        await client.GetDatabase(settings.Name).CreateCollectionAsync(Birko.Data.Models.StorageName.Of(typeof(T912CollatedDoc)),
            new CreateCollectionOptions { Collation = new Collation("en", strength: CollationStrength.Secondary) });
        var store = new AsyncMongoDBStore<T912CollatedDoc>();
        store.SetSettings(settings);
        await store.CreateAsync(new T912CollatedDoc { Code = "zebra" });
        await store.CreateAsync(new T912CollatedDoc { Code = "Zebra" });
        await store.CreateAsync(new T912CollatedDoc { Code = "apple" });
        var sync = new MongoDBStore<T912CollatedDoc>();
        sync.SetSettings(settings);
        return (store, sync);
    }

    [Fact]
    public async Task Reads_and_counts_compare_as_CSharp_on_a_collated_collection()
    {
        if (!_live.Ready()) return;
        var (store, sync) = await Seed();

        (await store.ReadAsync(x => x.Code == "zebra")).Select(x => x.Code).Should().Equal("zebra");
        (await store.CountAsync(x => x.Code == "zebra")).Should().Be(1);
        (await store.ReadFirstAsync(x => x.Code == "Zebra"))!.Code.Should().Be("Zebra");
        sync.Read(x => x.Code == "zebra").Select(x => x.Code).Should().Equal("zebra");
        sync.Count(x => x.Code == "zebra").Should().Be(1);
        sync.ReadFirst(x => x.Code == "Zebra")!.Code.Should().Be("Zebra");
    }

    [Fact]
    public async Task Filtered_writes_touch_only_what_CSharp_matches_on_a_collated_collection()
    {
        if (!_live.Ready()) return;
        var (store, sync) = await Seed();

        await store.UpdateAsync(x => x.Code == "zebra", new PropertyUpdate<T912CollatedDoc>().Increment(x => x.Hits, 1));
        sync.Update(x => x.Code == "Zebra", new PropertyUpdate<T912CollatedDoc>().Increment(x => x.Hits, 10));
        (await store.ReadAsync()).OrderBy(x => x.Code, StringComparer.Ordinal).Select(x => $"{x.Code}:{x.Hits}")
            .Should().Equal("Zebra:10", "apple:0", "zebra:1");

        await store.DeleteAsync(x => x.Code == "zebra");
        (await store.ReadAsync()).Select(x => x.Code).OrderBy(c => c, StringComparer.Ordinal).Should().Equal("Zebra", "apple");
        sync.Delete(x => x.Code == "apple");
        sync.Read().Select(x => x.Code).Should().Equal("Zebra");
    }
}
