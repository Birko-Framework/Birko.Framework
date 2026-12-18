using System;
using System.Linq;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.RavenDB.Stores;
using FluentAssertions;
using Raven.Client.Documents.Session;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.RavenDB.Tests.Stores;

/// <summary>
/// TASK-665, live RavenDB: <see cref="AsyncRavenDBStore{T}.UpdateIfAsync"/> is a compare-and-set. It loads the document
/// by id, applies the update only where the condition holds on it, and saves with optimistic concurrency, so concurrent
/// increments all land. Gated on <c>BIRKO_RAVEN_URL</c>; set <c>BIRKO_REQUIRE_LIVE</c> to make its absence a failure.
/// </summary>
public class Task665UpdateIfLiveTests(ITestOutputHelper output)
{
    public class Counter : AbstractModel
    {
        public string? State { get; set; }
        public int Hits { get; set; }
    }

    private AsyncRavenDBStore<Counter>? Open()
    {
        var url = Environment.GetEnvironmentVariable("BIRKO_RAVEN_URL");
        if (string.IsNullOrWhiteSpace(url))
        {
            const string message = "SKIPPED: no live RavenDB. Set BIRKO_RAVEN_URL; set BIRKO_REQUIRE_LIVE to make its absence a failure.";
            output.WriteLine(message);
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE")))
                throw new InvalidOperationException(message);
            return null;
        }
        var store = new AsyncRavenDBStore<Counter>();
        store.SetSettings(new Settings(url, "birko_task665_" + Guid.NewGuid().ToString("N")));
        return store;
    }

    [Fact]
    public async Task The_update_applies_only_where_the_condition_holds_on_the_stored_document()
    {
        if (Open() is not { } store) return;
        var id = await store.CreateAsync(new Counter { State = "open" });

        (await store.UpdateIfAsync(id, c => c.State == "closed", c => c.Hits = 99)).Should().BeNull();
        (await store.ReadAsync(id))!.Hits.Should().Be(0, "a condition that does not hold writes nothing");

        var written = await store.UpdateIfAsync(id, c => c.State == "open", c => { c.State = "closed"; c.Hits = 1; });
        written!.State.Should().Be("closed");
        (await store.ReadAsync(id))!.Hits.Should().Be(1);

        (await store.UpdateIfAsync(Guid.NewGuid(), _ => true, c => c.Hits = 5)).Should().BeNull("a missing document is not created");
    }

    [Fact]
    public async Task Concurrent_conditional_increments_all_land()
    {
        if (Open() is not { } store) return;
        var id = await store.CreateAsync(new Counter { State = "open" });
        const int writers = 8;
        await Task.WhenAll(Enumerable.Range(0, writers).Select(_ => Task.Run(() => store.UpdateIfAsync(id, _ => true, c => c.Hits++))));

        (await store.ReadAsync(id))!.Hits.Should().Be(writers, "a conflict is loaded again, never written over");
    }

    // ── TASK-1096 (the user's decision): inside a unit of work — decided now, enforced at commit; partial on RavenDB ──
    // The test that asserted the refusal is inverted, not deleted (rule 56).

    private static Birko.Data.RavenDB.UnitOfWork.RavenDbUnitOfWork UnitOf(AsyncRavenDBStore<Counter> store)
        => Birko.Data.RavenDB.UnitOfWork.RavenDbUnitOfWork.FromStore(store);

    [Fact]
    public async Task Inside_a_unit_of_work_it_decides_now_and_writes_at_commit()
    {
        using var deferred = Birko.Data.Stores.DeferredDecision.Allow();   // opted in: decided now, enforced at commit
        if (Open() is not { } store) return;
        var id = await store.CreateAsync(new Counter { State = "open" });

        await using (var uow = UnitOf(store))
        {
            await uow.BeginAsync();
            (await store.UpdateIfAsync(id, c => c.State == "closed", c => c.Hits = 99)).Should().BeNull();
            (await store.UpdateIfAsync(id, c => c.State == "open", c => { c.State = "closed"; c.Hits = 1; }))!.Hits.Should().Be(1);
            (await store.UpdateIfAsync(Guid.NewGuid(), _ => true, c => c.Hits = 5)).Should().BeNull();
            await uow.CommitAsync();
        }

        var stored = (await store.ReadAsync(id))!;
        stored.State.Should().Be("closed");
        stored.Hits.Should().Be(1);
    }

    [Fact]
    public async Task Inside_a_unit_of_work_a_cluster_wide_write_in_between_fails_the_commit()
    {
        using var deferred = Birko.Data.Stores.DeferredDecision.Allow();   // opted in: decided now, enforced at commit
        if (Open() is not { } store) return;
        var id = await store.CreateAsync(new Counter { State = "open" });
        var first = UnitOf(store);
        await first.BeginAsync();
        await store.UpdateIfAsync(id, _ => true, c => c.Hits = 1);

        await Task.Run(async () =>
        {
            await using var second = UnitOf(store);
            await second.BeginAsync();
            await store.UpdateIfAsync(id, _ => true, c => c.Hits = 2);
            await second.CommitAsync();
        });

        await FluentActions.Awaiting(() => first.CommitAsync()).Should().ThrowAsync<Raven.Client.Exceptions.ClusterTransactionConcurrencyException>();
        await first.DisposeAsync();
        (await store.ReadAsync(id))!.Hits.Should().Be(2, "the commit that lost is not applied");
    }

    /// <summary>
    /// The measured limit of the user's "guarded partly": RavenDB's cluster-wide commit does not see a plain write made
    /// after its load, and an explicit change vector is refused in a cluster-wide session — so that write is overwritten.
    /// Pinned so a change in the driver's behaviour is noticed.
    /// </summary>
    [Fact]
    public async Task Inside_a_unit_of_work_a_plain_write_in_between_is_overwritten_the_measured_limit()
    {
        using var deferred = Birko.Data.Stores.DeferredDecision.Allow();   // opted in: decided now, enforced at commit
        if (Open() is not { } store) return;
        var id = await store.CreateAsync(new Counter { State = "open" });
        var uow = UnitOf(store);
        await uow.BeginAsync();
        await store.UpdateIfAsync(id, _ => true, c => c.Hits = 1);

        // A plain session of its own: a store call here would join the unit of work's ambient session, which flows.
        using (var plain = store.DocumentStore!.OpenAsyncSession())
        {
            var theirs = await plain.LoadAsync<Counter>(RavenDocumentId.For(store.DocumentStore!, typeof(Counter), id));
            theirs!.Hits = 2;
            await plain.SaveChangesAsync();
        }
        await uow.CommitAsync();
        await uow.DisposeAsync();

        (await store.ReadAsync(id))!.Hits.Should().Be(1, "the cluster-wide commit wrote over the plain write (measured)");
    }

    [Fact]
    public async Task In_a_plain_session_a_write_in_between_fails_the_save()
    {
        using var deferred = Birko.Data.Stores.DeferredDecision.Allow();   // opted in: decided now, enforced at commit
        if (Open() is not { } store) return;
        var id = await store.CreateAsync(new Counter { State = "open" });
        using var session = store.DocumentStore!.OpenAsyncSession();
        store.SetTransactionContext(session);
        await store.UpdateIfAsync(id, _ => true, c => c.Hits = 1);
        store.SetTransactionContext(null);

        await store.UpdateIfAsync(id, _ => true, c => c.Hits = 2);

        await FluentActions.Awaiting(() => session.SaveChangesAsync()).Should().ThrowAsync<Raven.Client.Exceptions.ConcurrencyException>();
        (await store.ReadAsync(id))!.Hits.Should().Be(2);
    }

    /// <summary>
    /// Refusing is the default (TASK-1096's merge gate, the user's "claims refuse"): without DeferredDecision.Allow a
    /// conditional update inside a unit of work is refused — a single-winner claim must never win before anything is stored.
    /// </summary>
    [Fact]
    public async Task Inside_a_unit_of_work_without_opting_in_it_is_refused()
    {
        if (Open() is not { } store) return;
        var id = await store.CreateAsync(new Counter { State = "open" });
        await using var uow = UnitOf(store);
        await uow.BeginAsync();

        await FluentActions.Awaiting(() => store.UpdateIfAsync(id, c => c.State == "open", c => c.State = "used"))
            .Should().ThrowAsync<InvalidOperationException>().WithMessage("*DeferredDecision.Allow*");
        await uow.RollbackAsync();
    }

    /// <summary>A copy the unit of work already changed is not what is stored: deciding on it is refused.</summary>
    [Fact]
    public async Task Inside_a_unit_of_work_a_document_it_already_changed_is_refused()
    {
        if (Open() is not { } store) return;
        var id = await store.CreateAsync(new Counter { State = "open" });
        using var deferred = Birko.Data.Stores.DeferredDecision.Allow();
        await using var uow = UnitOf(store);
        await uow.BeginAsync();
        await store.UpdateIfAsync(id, _ => true, c => c.Hits = 1);

        await FluentActions.Awaiting(() => store.UpdateIfAsync(id, _ => true, c => c.Hits = 2))
            .Should().ThrowAsync<InvalidOperationException>().WithMessage("*already changed in this unit of work*");
        await uow.RollbackAsync();
    }

    /// <summary>An update that changes nothing is still written, so the commit still checks the decision.</summary>
    [Fact]
    public async Task Inside_a_unit_of_work_an_update_that_changes_nothing_is_still_checked_at_commit()
    {
        if (Open() is not { } store) return;
        var id = await store.CreateAsync(new Counter { State = "open" });
        using var deferred = Birko.Data.Stores.DeferredDecision.Allow();
        var first = UnitOf(store);
        await first.BeginAsync();
        await store.UpdateIfAsync(id, c => c.State == "open", c => c.State = "open");

        await Task.Run(async () =>
        {
            await using var second = UnitOf(store);
            await second.BeginAsync();
            await store.UpdateIfAsync(id, _ => true, c => c.State = "closed");
            await second.CommitAsync();
        });

        await FluentActions.Awaiting(() => first.CommitAsync()).Should().ThrowAsync<Raven.Client.Exceptions.ClusterTransactionConcurrencyException>();
        await first.DisposeAsync();
    }

    /// <summary>A callback that throws partway leaves nothing for the commit: the half-changed document is not written.</summary>
    [Fact]
    public async Task Inside_a_unit_of_work_a_callback_that_throws_leaves_nothing_to_commit()
    {
        if (Open() is not { } store) return;
        var id = await store.CreateAsync(new Counter { State = "open" });
        using var deferred = Birko.Data.Stores.DeferredDecision.Allow();
        await using (var uow = UnitOf(store))
        {
            await uow.BeginAsync();
            await FluentActions.Awaiting(() => store.UpdateIfAsync(id, _ => true, c => { c.State = "half"; throw new FormatException(); }))
                .Should().ThrowAsync<FormatException>();
            await uow.CommitAsync();
        }

        (await store.ReadAsync(id))!.State.Should().Be("open");
    }
}
