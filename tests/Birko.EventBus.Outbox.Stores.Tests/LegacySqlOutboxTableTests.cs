using Birko.Data.InMemory.Stores;
using Birko.Data.JSON.Stores;
using Birko.Data.SQL.SqLite.Stores;
using Birko.Data.Stores;
using Birko.Data.XML.Stores;
using Birko.EventBus.Outbox.Publishing;
using Birko.EventBus.Outbox.Stores.Models;
using Birko.Tests.Shared;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Birko.EventBus.Outbox.Stores.Tests;

/// <summary>
/// TASK-1043 — a <c>__Outbox</c> table the deleted <c>Birko.EventBus.Outbox.SQL</c> package wrote, read and written
/// through the factory store. <c>Fixtures/LegacySqLiteOutboxDatabase.sql</c> was dumped from that package's own store
/// before it was deleted (claim and publish times then pinned to fixed dates): entry 1 pending after two failures with
/// headers, 2 left in Publishing by a processor, 3 published, 4 failed.
/// </summary>
public sealed class LegacySqlOutboxTableTests : IDisposable
{
    private readonly string _dir = TestTempDirectory.Create("task1043-legacy");

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        TestTempDirectory.Delete(_dir);
    }

    private static Guid G(int n) => Guid.Parse($"aaaaaaaa-0000-0000-0000-{n:000000000000}");

    private bool _loaded;

    /// <summary>A new factory over the legacy database, loaded from the fixture on the first call.</summary>
    private IStoreFactory Factory()
    {
        var db = Path.Combine(_dir, "outbox.db");
        if (_loaded) return Birko.Data.Stores.StoreFactory.Create("SqLite", db, p => p.AddSqLite());
        _loaded = true;
        using (var c = new SqliteConnection($"Data Source={db}"))
        {
            c.Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "LegacySqLiteOutboxDatabase.sql"));
            cmd.ExecuteNonQuery();
        }
        return Birko.Data.Stores.StoreFactory.Create("SqLite", db, p => p.AddSqLite());
    }

    [Fact]
    public async Task The_rows_read_as_they_are_and_the_outbox_works_on_them()
    {
        var store = new FactoryOutboxStore(Factory());

        var claimed = await store.GetPendingAsync(10, 5);

        claimed.Select(e => e.Guid).Should().Equal(G(1), G(2));
        var first = claimed[0];
        first.EventGuid.Should().Be(G(101));
        first.Payload.Should().Be("{\"id\":1}");
        first.CorrelationGuid.Should().Be(G(201));
        first.TenantGuid.Should().Be(G(301));
        first.Headers.Should().ContainKey("trace").WhoseValue.Should().Be("abc");
        first.Attempts.Should().Be(2);
        first.LastError.Should().Be("first try failed again");
        claimed[1].Attempts.Should().Be(1, "entry 2 was held in Publishing past the claim timeout, so it is reclaimed and counted");

        await store.MarkPublishedAsync(first);
        await store.CleanupAsync(new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc));

        var rows = (await Factory().GetAsyncStore<OutboxEntryModel>().ReadAsync()).ToDictionary(r => r.Guid!.Value);
        rows.Keys.Should().BeEquivalentTo([G(2)], "1 was published and, like 3 and 4, settled before the cutoff");

        var fresh = new OutboxEntry { EventGuid = Guid.NewGuid(), EventType = "OrderPlaced", Payload = "{}", Source = "sales" };
        await store.SaveAsync(fresh);
        (await new FactoryOutboxStore(Factory()).GetPendingAsync(10, 5)).Should().ContainSingle().Which.Guid.Should().Be(fresh.Guid);
    }
}

/// <summary>TASK-1043 — <c>AddOutbox(factory)</c> and the backends it refuses.</summary>
public sealed class OutboxStoreRegistrationTests : IDisposable
{
    private readonly string _dir = TestTempDirectory.Create("task1043-di");

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        TestTempDirectory.Delete(_dir);
    }

    [Fact]
    public void The_outbox_is_registered_over_the_factory_with_its_processor()
    {
        var factory = Birko.Data.Stores.StoreFactory.Create("SqLite", Path.Combine(_dir, "o.db"), p => p.AddSqLite());
        var services = new ServiceCollection().AddOutbox(factory, o => o.MaxAttempts = 3);

        services.Should().Contain(d => d.ServiceType == typeof(OutboxProcessor));
        using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<IOutboxStore>().Should().BeOfType<FactoryOutboxStore>()
            .And.BeSameAs(provider.GetRequiredService<IOutboxStore>());
        provider.GetRequiredService<OutboxOptions>().MaxAttempts.Should().Be(3);
    }

    [Fact]
    public async Task The_resolved_store_works_end_to_end()
    {
        var factory = Birko.Data.Stores.StoreFactory.Create("SqLite", Path.Combine(_dir, "e2e.db"), p => p.AddSqLite());
        using var provider = new ServiceCollection().AddOutbox(factory).BuildServiceProvider();
        var store = provider.GetRequiredService<IOutboxStore>();
        var entry = new OutboxEntry { EventGuid = Guid.NewGuid(), EventType = "ViaDi", Payload = "{}", Source = "tests" };

        await store.SaveAsync(entry);

        (await store.GetPendingAsync(10, maxAttempts: 5)).Should().ContainSingle(e => e.Guid == entry.Guid);
    }

    [Theory]
    [InlineData("Json")]
    [InlineData("Xml")]
    public void A_backend_without_a_compare_and_set_is_refused_even_with_the_opt_in(string backend)
    {
        var factory = Birko.Data.Stores.StoreFactory.Create(backend, _dir, p => p.AddJson().AddXml());

        FluentActions.Invoking(() => new ServiceCollection().AddOutbox(factory, allowNonTransactional: true))
            .Should().Throw<ArgumentException>().WithMessage($"*'{backend}' store backend cannot hold the outbox*");
    }

    [Fact]
    public void A_backend_that_cannot_share_the_transaction_needs_the_opt_in()
    {
        var factory = Birko.Data.Stores.StoreFactory.Create("InMemory", null, p => p.AddInMemory());

        FluentActions.Invoking(() => new FactoryOutboxStore(factory))
            .Should().Throw<ArgumentException>().WithMessage("*'InMemory'*allowNonTransactional*");
        FluentActions.Invoking(() => new FactoryOutboxStore(factory, allowNonTransactional: true)).Should().NotThrow();
    }
}
