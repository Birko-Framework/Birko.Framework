using System;
using System.Threading.Tasks;
using Birko.Data.MongoDB.Stores;
using Birko.Data.MongoDB.Tests.Stores;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.MongoDB.Tests;

public class T456MongoRow : Birko.Data.MongoDB.Models.MongoDBModel { public string? Name { get; set; } }

/// <summary>
/// TASK-456: the Guid the stores read after a store delegate ran is checked, not dereferenced. A delegate that clears the
/// Guid on the entity itself is refused by name; it was "Nullable object must have a value" behind a CS8629 warning.
/// Gated on BIRKO_MONGO_HOST.
/// </summary>
public sealed class Task456RequireIdentityLiveTests : IDisposable
{
    private readonly MongoLive _live;
    public Task456RequireIdentityLiveTests(ITestOutputHelper output) => _live = new MongoLive(output);
    public void Dispose() => _live.Dispose();

    [Fact]
    public void Sync_create_with_a_delegate_that_clears_the_Guid_is_refused_by_name()
    {
        if (!_live.Ready()) return;
        var store = new MongoDBStore<T456MongoRow>();
        store.SetSettings(_live.NewSettings());
        var act = () => store.Create(new T456MongoRow { Name = "a" }, row => { row.Guid = null; return row; });
        act.Should().Throw<InvalidOperationException>().WithMessage("*store delegate must not clear the identity*");
    }

    [Fact]
    public async Task Async_create_with_a_delegate_that_clears_the_Guid_is_refused_by_name()
    {
        if (!_live.Ready()) return;
        var store = new AsyncMongoDBStore<T456MongoRow>();
        store.SetSettings(_live.NewSettings());
        var act = () => store.CreateAsync(new T456MongoRow { Name = "a" }, row => { row.Guid = null; return row; });
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*store delegate must not clear the identity*");
    }
}
