using System;
using System.IO;
using Birko.Data.Patterns.Decorators;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.Repositories;
using Birko.Data.SQL.SqLite.Stores;
using Birko.Data.SQL.Stores;
using FluentAssertions;
using Xunit;

namespace Birko.Data.SQL.SqLite.Tests;

/// <summary>
/// TASK-1130 (decided: align): <c>AsyncSqlModelRepository&lt;T&gt;.Connector</c> unwraps store decorators, as every other SQL
/// repository's <c>Connector</c> does (<c>GetUnwrappedStore</c>). It read <c>Store as ISqlConnectedStore</c>, so a repository
/// whose store a subclass wraps (its <c>Store</c> setter is protected) answered null.
/// </summary>
public sealed class Task1130AsyncSqlRepositoryConnectorTests : IDisposable
{
    [Birko.Data.SQL.Attributes.Table("T1130Items")]
    public class T1130Item : Birko.Data.Models.AbstractModel, Birko.Data.Models.IDefault
    {
        public string Name { get; set; } = null!;
        public bool IsDefault { get; set; }
    }

    /// <summary>A repository that decorates its store, as a subclass may.</summary>
    private sealed class DecoratingRepository : AsyncSqlModelRepository<T1130Item>
    {
        public DecoratingRepository(IAsyncSqlBulkStore<T1130Item> store) : base(store)
            => Store = new AsyncDefaultStoreWrapper<IAsyncSqlBulkStore<T1130Item>, T1130Item>(store);
    }

    private readonly string _root = Path.Combine(Path.GetTempPath(), $"birko-t1130-{Guid.NewGuid():N}");

    public Task1130AsyncSqlRepositoryConnectorTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try { Directory.Delete(_root, true); } catch { }
    }

    private AsyncDataBaseBulkStore<SqLiteConnector, T1130Item> NewStore()
    {
        var store = new AsyncDataBaseBulkStore<SqLiteConnector, T1130Item>();
        store.SetSettings(new SqLiteSettings(_root, "t1130.db"));
        return store;
    }

    [Fact]
    public void The_connector_is_found_through_a_decorator()
    {
        var store = NewStore();
        new DecoratingRepository(store).Connector.Should().BeSameAs(store.Connector);
    }

    [Fact]
    public void The_connector_of_an_undecorated_store_is_its_own()
    {
        var store = NewStore();
        new AsyncSqlModelRepository<T1130Item>(store).Connector.Should().BeSameAs(store.Connector).And.NotBeNull();
    }
}
