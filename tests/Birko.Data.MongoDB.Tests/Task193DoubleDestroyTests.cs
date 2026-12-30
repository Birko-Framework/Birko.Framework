using Birko.Data.MongoDB.Models;
using Birko.Data.MongoDB.Repositories;
using Birko.Data.MongoDB.Stores;
using FluentAssertions;
using Xunit;

namespace Birko.Data.MongoDB.Tests;

/// <summary>
/// TASK-193, SH-L392 / SH-T696-23: a repository's Destroy called base.Destroy, which destroys the store (through any
/// decorators, which all forward it), and then destroyed the unwrapped backend store a second time. The overrides are
/// removed: one Destroy destroys the store once. No server needed: the store only counts.
/// </summary>
public class Task193DoubleDestroyTests
{
    public class Doc : MongoDBModel { public string? Name { get; set; } }

    private sealed class CountingStore : MongoDBStore<Doc>
    {
        public int Destroys;
        protected override void DestroyCore() => Destroys++;
    }

    [Fact]
    public void A_repository_destroys_its_store_once()
    {
        var store = new CountingStore();
        new MongoDBModelRepository<Doc>(store).Destroy();
        store.Destroys.Should().Be(1);
    }
}
