using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Birko.Configuration;
using Birko.Data.InMemory.Stores;
using Birko.Data.Models;
using Birko.Data.Patterns.IndexManagement;
using Birko.Data.SQL.SqLite.Stores;
using Birko.Data.Stores;
using Birko.Security.OAuth.Server.Extensions;
using Birko.Security.OAuth.Server.Models;
using Birko.Security.OAuth.Server.Models.Persistence;
using Birko.Security.OAuth.Server.Stores;
using Birko.Security.OAuth.Server.Stores.Factory;
using Birko.Tests.Shared;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Birko.Security.OAuth.Server.StoreFactory.Tests;

/// <summary>
/// TASK-1023: a lookup index the OAuth factory stores cannot create degrades and is reported (rule 49): the store keeps
/// working, the callback given to <c>AddOAuthServerStores</c> is told, a throwing callback breaks nothing (rule 25), and
/// the explicit <see cref="OAuthServerStoreIndexes.EnsureAsync"/> throws instead.
/// </summary>
public sealed class OAuthStoreIndexFailureTests : IDisposable
{
    /// <summary>An InMemory factory that claims to index, and fails or throws on demand.</summary>
    private sealed class FailingIndexFactory : IStoreFactory, IIndexingStoreFactory
    {
        private readonly IStoreFactory _inner = Birko.Data.Stores.StoreFactory.Create("InMemory", null, p => p.AddInMemory());
        public bool Throw { get; init; }

        /// <summary>Throw on this many calls, then report failures as usual.</summary>
        public int ThrowTimes { get; init; }

        public int Calls;

        public string Backend => _inner.Backend;
        public ISettings Settings => _inner.Settings;
        public IAsyncBulkStore<T> GetAsyncStore<T>() where T : AbstractModel => _inner.GetAsyncStore<T>();

        public Task<IReadOnlyList<IndexEnsureFailure>> EnsureIndexesAsync(Type modelType, IReadOnlyList<IndexDefinition> indexes, CancellationToken ct = default)
        {
            var call = Interlocked.Increment(ref Calls);
            if (Throw || call <= ThrowTimes) throw new InvalidOperationException("index server unreachable");
            IReadOnlyList<IndexEnsureFailure> failures = indexes
                .Select(i => new IndexEnsureFailure(modelType, i.Name, modelType.Name, new DataException("cannot build " + i.Name)))
                .ToList();
            return Task.FromResult(failures);
        }
    }

    private readonly string _dir = TestTempDirectory.Create("task1023-oauth-indexes");

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        TestTempDirectory.Delete(_dir);
    }

    private static IOAuthClientStore Clients(IStoreFactory factory, Action<IndexEnsureFailure>? onFailure) =>
        new ServiceCollection().AddOAuthServerStores(factory, onFailure).BuildServiceProvider().GetRequiredService<IOAuthClientStore>();

    [Fact]
    public async Task A_failed_index_is_reported_and_the_store_still_works()
    {
        var factory = new FailingIndexFactory();
        var reported = new List<IndexEnsureFailure>();
        var clients = Clients(factory, reported.Add);

        await clients.CreateAsync(new OAuthClient { ClientId = "web", Name = "Web" });
        (await clients.GetByClientIdAsync("web"))!.Name.Should().Be("Web", "lookups scan without the index");

        reported.Select(f => f.IndexName).Should().BeEquivalentTo(
            OAuthServerStoreIndexes.Declared[typeof(OAuthClientEntity)].Select(i => i.Name));
        factory.Calls.Should().Be(1, "the ensure runs once per store, not per call");
    }

    [Fact]
    public async Task A_throwing_ensure_is_reported_too_and_a_throwing_callback_breaks_nothing()
    {
        var factory = new FailingIndexFactory { Throw = true };
        var reported = 0;
        var clients = Clients(factory, _ => { reported++; throw new InvalidOperationException("handler bug"); });

        await clients.CreateAsync(new OAuthClient { ClientId = "web", Name = "Web" });

        (await clients.GetByClientIdAsync("web")).Should().NotBeNull();
        reported.Should().Be(2, "a thrown ensure is reported, as one failure, and retried by the next call, which reports again");
    }

    [Fact]
    public async Task A_thrown_ensure_is_tried_again_on_the_next_call_but_reported_failures_are_not()
    {
        var factory = new FailingIndexFactory { ThrowTimes = 1 };
        var clients = Clients(factory, _ => { });

        await clients.GetByClientIdAsync("a");   // throws inside: reported, and forgotten
        await clients.GetByClientIdAsync("b");   // tried again: reports index failures this time
        await clients.GetByClientIdAsync("c");   // those are not re-run on every call

        factory.Calls.Should().Be(2);
    }

    [Fact]
    public async Task Destroying_the_storage_makes_the_next_call_ensure_again()
    {
        var factory = new FailingIndexFactory();
        var clients = Clients(factory, _ => { });

        await clients.GetByClientIdAsync("a");
        await clients.DestroyAsync();
        await clients.GetByClientIdAsync("b");

        factory.Calls.Should().Be(2, "a dropped table has lost its indexes");
    }

    [Fact]
    public async Task A_SQL_factory_refuses_a_field_that_is_no_column_and_still_creates_the_others()
    {
        var factory = Birko.Data.Stores.StoreFactory.Create("SqLite", Path.Combine(_dir, "unknown.db"), p => p.AddSqLite());
        await factory.GetAsyncStore<AuthorizationCode>().InitAsync();

        var failures = await ((IIndexingStoreFactory)factory).EnsureIndexesAsync(typeof(AuthorizationCode), new[]
        {
            new IndexDefinition { Name = "ix_bad", Fields = new[] { IndexField.Ascending("NoSuchProperty") } },
            new IndexDefinition { Name = "ix_good", Fields = new[] { IndexField.Ascending(nameof(AuthorizationCode.Code)) } },
        });

        failures.Should().ContainSingle().Which.IndexName.Should().Be("ix_bad");
        failures[0].Error.Message.Should().Contain("NoSuchProperty");
        var manager = new Birko.Data.SQL.SQLite.IndexManagement.SqLiteIndexManager(
            ((Birko.Data.SQL.Stores.ISqlStoreFactory)factory).GetConnector());
        (await manager.ExistsAsync("ix_good", Birko.Data.SQL.DataBase.LoadTable(typeof(AuthorizationCode)).Name)).Should().BeTrue();
    }

    [Fact]
    public async Task The_explicit_ensure_throws_with_every_failure()
    {
        var act = () => OAuthServerStoreIndexes.EnsureAsync(new FailingIndexFactory());

        var thrown = (await act.Should().ThrowAsync<AggregateException>()).Which;
        thrown.InnerExceptions.Should().HaveCount(OAuthServerStoreIndexes.Declared.Values.Sum(v => v.Count));
    }

    [Fact]
    public async Task The_explicit_ensure_creates_every_index_on_a_fresh_SQLite_database()
    {
        var factory = Birko.Data.Stores.StoreFactory.Create("SqLite", Path.Combine(_dir, "explicit.db"), p => p.AddSqLite());

        await OAuthServerStoreIndexes.EnsureAsync(factory);

        var connector = ((Birko.Data.SQL.Stores.ISqlStoreFactory)factory).GetConnector();
        var manager = new Birko.Data.SQL.SQLite.IndexManagement.SqLiteIndexManager(connector);
        foreach (var (type, indexes) in OAuthServerStoreIndexes.Declared)
            foreach (var index in indexes)
                (await manager.ExistsAsync(index.Name, Birko.Data.SQL.DataBase.LoadTable(type).Name))
                    .Should().BeTrue($"{index.Name} on {type.Name}");
    }

    [Fact]
    public async Task A_factory_without_the_capability_is_a_no_op()
    {
        var factory = Birko.Data.Stores.StoreFactory.Create("InMemory", null, p => p.AddInMemory());

        var act = () => OAuthServerStoreIndexes.EnsureAsync(factory);
        await act.Should().NotThrowAsync();
    }
}
