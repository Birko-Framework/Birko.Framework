using System.Linq;
using System.Threading.Tasks;
using Birko.Data.InMemory.Stores;
using Birko.Data.Stores;
using FluentAssertions;
using Xunit;

namespace Birko.Data.InMemory.Tests;

/// <summary>
/// TASK-138 — <c>await store.ReadAsync()</c> reads everything. It did not compile (CS0121: the read-all overload and the
/// filtered one were both callable with no arguments); the filtered overload's <c>filter</c> has no default now. The
/// compiler is the first oracle; these pin what the call returns, on the class and through the interface.
/// </summary>
public class Task138ReadAllTests
{
    private static async Task<AsyncInMemoryStore<TestModel>> Seeded()
    {
        var store = new AsyncInMemoryStore<TestModel>();
        await store.CreateAsync(new[] { new TestModel { Name = "a" }, new TestModel { Name = "b" }, new TestModel { Name = "c" } });
        return store;
    }

    [Fact]
    public async Task ReadAsync_with_no_arguments_reads_every_entity()
    {
        var store = await Seeded();
        (await store.ReadAsync()).Select(x => x.Name).Should().BeEquivalentTo("a", "b", "c");
    }

    [Fact]
    public async Task ReadAsync_with_no_arguments_reads_every_entity_through_the_interface()
    {
        IAsyncBulkStore<TestModel> store = await Seeded();
        (await store.ReadAsync()).Select(x => x.Name).Should().BeEquivalentTo("a", "b", "c");
    }

    [Fact]
    public async Task A_null_filter_still_reads_every_entity()
    {
        var store = await Seeded();
        (await store.ReadAsync(filter: null)).Should().HaveCount(3, "read-everything for a null filter is documented API (TASK-109)");
    }
}
