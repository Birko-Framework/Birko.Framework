using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq.Expressions;
using Birko.Data.CosmosDB.Stores;
using Birko.Data.ElasticSearch.Stores;
using Birko.Data.ElasticSearch.UnitOfWork;
using Birko.Data.InMemory.Stores;
using Birko.Data.JSON.Stores;
using Birko.Data.Models;
using Birko.Data.MongoDB.Stores;
using Birko.Data.MongoDB.UnitOfWork;
using Birko.Data.Patterns.UnitOfWork;
using Birko.Data.RavenDB.Stores;
using Birko.Data.RavenDB.UnitOfWork;
using Birko.Data.SQL.MSSql.Stores;
using Birko.Data.SQL.MySQL.Stores;
using Birko.Data.SQL.PostgreSQL.Stores;
using Birko.Data.SQL.SqLite.Stores;
using Birko.Data.SQL.Stores;
using Birko.Data.Stores;
using Birko.Data.XML.Stores;
using Birko.EventBus.Outbox.Stores.Models;
using Birko.Tests.Shared;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;
using Xunit.Abstractions;
using Birko.Data.SQL.UnitOfWork;

namespace Birko.EventBus.Outbox.Stores.Tests;

/// <summary>A business row written beside an outbox entry, for the rollback tests.</summary>
[Table("t1043_orders")]
public class OutboxTestOrder : AbstractModel
{
    [Key]
    public override Guid? Guid { get; set; }

    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;
}

/// <summary>
/// TASK-1043 — the outbox over each backend's <see cref="IStoreFactory"/>. The claim and mark cases are the deleted
/// <c>Birko.EventBus.Outbox.SQL</c> suite's (round trip, TASK-451, TASK-710), run on every backend; "two processors" are
/// two factory objects over the same storage, as two processes would hold. The unit-of-work cases measure whether the
/// outbox write shares the business write's transaction, which is what <see cref="OutboxStoreBackends.Transactional"/>
/// records.
/// </summary>
public abstract class OutboxStoreContract : IAsyncLifetime
{
    protected static readonly Action<StoreProviders> All = p => p
        .AddInMemory().AddJson().AddXml().AddSqLite().AddPostgreSQL().AddMySQL().AddMSSql()
        .AddMongoDB().AddElasticSearch().AddRavenDB().AddCosmosDB();

    /// <summary>Short enough to wait out, long enough that a slow backend's own round trips do not make a claim stale.</summary>
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan PastTimeout = TimeSpan.FromSeconds(2.5);

    protected abstract bool Ready();

    /// <summary>A factory over this test's storage; each call a new object, as a second process would hold.</summary>
    protected abstract IStoreFactory NewFactory();

    /// <summary>Whether the backend is expected in <see cref="OutboxStoreBackends.Transactional"/>.</summary>
    protected virtual bool Transactional => true;

    /// <summary>
    /// The backend's unit of work over <paramref name="factory"/>'s database, constructed in the caller's flow (an
    /// ambient boundary is installed by the constructor); null when the backend has none.
    /// </summary>
    protected abstract IUnitOfWork? NewUnitOfWork(IStoreFactory factory);

    private IStoreFactory? _first;
    protected IStoreFactory First => _first ??= NewFactory();

    public async Task InitializeAsync()
    {
        if (!Ready()) return;
        await First.GetAsyncStore<OutboxEntryModel>().DestroyAsync();
        await First.GetAsyncStore<OutboxTestOrder>().DestroyAsync();
        // Create both outside any unit of work: MySQL commits a transaction on DDL.
        await First.GetAsyncStore<OutboxEntryModel>().CountAsync();
        await First.GetAsyncStore<OutboxTestOrder>().CountAsync();
    }

    public async Task DisposeAsync()
    {
        if (!Ready()) return;
        await First.GetAsyncStore<OutboxEntryModel>().DestroyAsync();
        await First.GetAsyncStore<OutboxTestOrder>().DestroyAsync();
    }

    /// <summary>Runs a hook just before its next compare-and-set, so a second processor can act in that gap.</summary>
    private sealed class GapOutboxStore(IStoreFactory factory, bool allowNonTransactional, TimeSpan timeout)
        : FactoryOutboxStore(factory, allowNonTransactional, timeout)
    {
        public Func<Task>? BeforeNextConditionalUpdate { get; set; }

        protected override async Task<OutboxEntryModel?> UpdateIfAsync(
            Guid id, Expression<Func<OutboxEntryModel, bool>> condition, Action<OutboxEntryModel> update, CancellationToken ct)
        {
            var hook = BeforeNextConditionalUpdate;
            BeforeNextConditionalUpdate = null;
            if (hook != null) await hook();
            return await base.UpdateIfAsync(id, condition, update, ct);
        }
    }

    private GapOutboxStore NewStore(TimeSpan? timeout = null) => new(NewFactory(), !Transactional, timeout ?? Timeout);

    private Task<OutboxEntryModel?> Row(Guid id) => ((IAsyncReadStore<OutboxEntryModel>)First.GetAsyncStore<OutboxEntryModel>()).ReadAsync(id);

    private static OutboxEntry Entry(int minute = 0) => new()
    {
        EventGuid = Guid.NewGuid(), EventType = "OrderPlaced", Payload = "{}", Source = "tests",
        CreatedAt = new DateTime(2026, 12, 1, 10, minute, 0, DateTimeKind.Utc),
    };

    private static async Task<OutboxEntry> SavedAndClaimed(IOutboxStore store)
    {
        var entry = Entry();
        await store.SaveAsync(entry);
        var claimed = await store.GetPendingAsync(10, 5);
        claimed.Should().ContainSingle();
        return claimed[0];
    }

    // ---- TASK-1174: several entries in one call ------------------------------------------------------------------------

    [Fact]
    public async Task SaveMany_writes_every_entry()
    {
        if (!Ready()) return;
        var store = NewStore();
        var entries = new[] { Entry(1), Entry(2), Entry(3) };

        await store.SaveManyAsync(entries);

        (await store.GetPendingAsync(10, 5)).Select(e => e.Guid).Should().BeEquivalentTo(entries.Select(e => e.Guid));
    }

    [Fact]
    public async Task SaveMany_of_nothing_writes_nothing_and_a_null_batch_or_entry_is_refused()
    {
        if (!Ready()) return;
        var store = NewStore();

        await store.SaveManyAsync(Array.Empty<OutboxEntry>());
        (await store.GetPendingAsync(10, 5)).Should().BeEmpty();

        await FluentActions.Awaiting(() => store.SaveManyAsync(null!)).Should().ThrowAsync<ArgumentNullException>();
        await FluentActions.Awaiting(() => store.SaveManyAsync(new[] { Entry(1), null! }))
            .Should().ThrowAsync<ArgumentException>().WithMessage("*position 1*");
        (await store.GetPendingAsync(10, 5)).Should().BeEmpty("a refused batch writes nothing");
    }

    [Fact]
    public async Task SaveMany_in_a_rolled_back_unit_of_work_writes_nothing()
    {
        if (!Ready() || !Transactional) return;
        var store = NewStore();
        var uow = NewUnitOfWork(First);
        if (uow == null) return;
        await using (uow)
        {
            await uow.BeginAsync();
            await store.SaveManyAsync(new[] { Entry(1), Entry(2) });
            await uow.RollbackAsync();
        }

        (await NewStore().GetPendingAsync(10, 5)).Should().BeEmpty();
    }

    [Fact]
    public void The_backend_is_classified_as_measured()
    {
        if (!Ready()) return;
        OutboxStoreBackends.IsTransactional(First).Should().Be(Transactional);
    }

    // ---- round trip ------------------------------------------------------------------------------------------------

    [Fact]
    public async Task A_saved_entry_comes_back_as_pending_with_its_fields()
    {
        if (!Ready()) return;
        var store = NewStore(TimeSpan.FromMinutes(5));
        var entry = Entry();
        entry.CorrelationGuid = Guid.NewGuid();
        entry.TenantGuid = Guid.NewGuid();
        entry.Headers["trace"] = "abc";
        await store.SaveAsync(entry);

        var claimed = await store.GetPendingAsync(10, 5);

        claimed.Should().ContainSingle();
        var got = claimed[0];
        got.Guid.Should().Be(entry.Guid);
        got.EventGuid.Should().Be(entry.EventGuid);
        got.EventType.Should().Be("OrderPlaced");
        got.CorrelationGuid.Should().Be(entry.CorrelationGuid);
        got.TenantGuid.Should().Be(entry.TenantGuid);
        got.Headers.Should().ContainKey("trace").WhoseValue.Should().Be("abc");
        got.Status.Should().Be(OutboxStatus.Publishing);
        got.ClaimToken.Should().NotBeNull();
    }

    [Fact]
    public async Task Entries_survive_a_new_store_instance()
    {
        if (!Ready()) return;
        var entry = Entry();
        await NewStore().SaveAsync(entry);

        (await NewStore().GetPendingAsync(10, 5)).Should().ContainSingle().Which.Guid.Should().Be(entry.Guid);
    }

    [Fact]
    public async Task A_claimed_entry_is_not_handed_to_a_second_processor()
    {
        if (!Ready()) return;
        var a = NewStore(TimeSpan.FromMinutes(5));
        await SavedAndClaimed(a);

        (await NewStore(TimeSpan.FromMinutes(5)).GetPendingAsync(10, 5)).Should().BeEmpty();
    }

    [Fact]
    public async Task Two_processors_claiming_at_once_each_entry_goes_to_one()
    {
        if (!Ready()) return;
        var a = NewStore(TimeSpan.FromMinutes(5));
        var b = NewStore(TimeSpan.FromMinutes(5));
        var entry = Entry();
        await a.SaveAsync(entry);

        List<OutboxEntry>? bGot = null;
        a.BeforeNextConditionalUpdate = async () => bGot = [.. await b.GetPendingAsync(10, 5)];
        var aGot = await a.GetPendingAsync(10, 5);

        bGot.Should().ContainSingle("B claimed it in A's gap");
        aGot.Should().BeEmpty("both read it pending; only one claim may win");
    }

    [Fact]
    public async Task MarkPublished_takes_the_entry_out_of_the_pending_set()
    {
        if (!Ready()) return;
        var store = NewStore();
        var claim = await SavedAndClaimed(store);

        await store.MarkPublishedAsync(claim);
        await Task.Delay(PastTimeout);

        (await store.GetPendingAsync(10, 5)).Should().BeEmpty();
        var row = await Row(claim.Guid);
        row!.Status.Should().Be((int)OutboxStatus.Published);
        row.PublishedAt.Should().NotBeNull();
        row.ClaimToken.Should().BeNull();
    }

    [Fact]
    public async Task MarkFailed_below_the_cap_returns_the_entry_to_pending_and_at_the_cap_stops_it()
    {
        if (!Ready()) return;
        var store = NewStore(TimeSpan.FromMinutes(5));
        var claim = await SavedAndClaimed(store);

        await store.MarkFailedAsync(claim, "transport down", maxAttempts: 2);
        var again = await store.GetPendingAsync(10, 2);
        again.Should().ContainSingle().Which.Attempts.Should().Be(1);

        await store.MarkFailedAsync(again[0], new string('x', 2500), maxAttempts: 2);
        (await store.GetPendingAsync(10, 2)).Should().BeEmpty();
        var row = await Row(claim.Guid);
        row!.Status.Should().Be((int)OutboxStatus.Failed);
        row.Attempts.Should().Be(2);
        row.LastError.Should().HaveLength(2000);
    }

    [Fact]
    public async Task GetPending_honours_the_batch_size_and_creation_order()
    {
        if (!Ready()) return;
        var store = NewStore(TimeSpan.FromMinutes(5));
        var entries = Enumerable.Range(0, 5).Select(i => Entry(minute: 10 - i)).ToList();
        foreach (var e in entries) await store.SaveAsync(e);

        var got = await store.GetPendingAsync(2, 5);

        got.Select(e => e.Guid).Should().Equal(entries[4].Guid, entries[3].Guid);
        (await store.GetPendingAsync(0, 5)).Should().BeEmpty();
    }

    [Fact]
    public async Task SaveAsync_refuses_a_null_entry()
    {
        if (!Ready()) return;
        await FluentActions.Awaiting(() => NewStore().SaveAsync(null!)).Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task Cleanup_removes_settled_entries_only()
    {
        if (!Ready()) return;
        var store = NewStore(TimeSpan.FromMinutes(5));
        var published = await SavedAndClaimed(store);
        await store.MarkPublishedAsync(published);
        var failed = await SavedAndClaimed(store);
        await store.MarkFailedAsync(failed, "x", maxAttempts: 1);
        var pending = Entry();
        await store.SaveAsync(pending);

        await store.CleanupAsync(new DateTime(2026, 12, 2, 0, 0, 0, DateTimeKind.Utc));

        (await Row(published.Guid)).Should().BeNull();
        (await Row(failed.Guid)).Should().BeNull();
        (await Row(pending.Guid)).Should().NotBeNull("a pending entry is never cleaned up, however old");
    }

    // ---- TASK-451 / TASK-710: the lease and the claim fence --------------------------------------------------------

    [Fact]
    public async Task A_stale_entry_is_reclaimed_by_one_processor_only()
    {
        if (!Ready()) return;
        var a = NewStore();
        var b = NewStore();
        await SavedAndClaimed(a);
        await Task.Delay(PastTimeout);

        var bGot = -1;
        a.BeforeNextConditionalUpdate = async () => bGot = (await b.GetPendingAsync(10, 5)).Count;
        var aGot = (await a.GetPendingAsync(10, 5)).Count;

        bGot.Should().Be(1, "B reclaimed it in the gap");
        aGot.Should().Be(0, "the entry is no longer stale once B reclaimed it");
    }

    [Fact]
    public async Task A_late_pending_claim_does_not_win_over_an_attempt_made_in_between()
    {
        if (!Ready()) return;
        var a = NewStore(TimeSpan.FromMinutes(5));
        var b = NewStore(TimeSpan.FromMinutes(5));
        var entry = Entry();
        await a.SaveAsync(entry);

        a.BeforeNextConditionalUpdate = async () =>
        {
            var got = await b.GetPendingAsync(10, 5);
            await b.MarkFailedAsync(got[0], "transport down", maxAttempts: 5);
        };
        (await a.GetPendingAsync(10, 5)).Should().BeEmpty("A read the entry at 0 attempts; it has 1 now");

        var row = await Row(entry.Guid);
        row!.Attempts.Should().Be(1);
        row.Status.Should().Be((int)OutboxStatus.Pending);
    }

    [Fact]
    public async Task A_reclaimed_processors_marks_do_not_overwrite_the_new_holder()
    {
        if (!Ready()) return;
        var a = NewStore();
        var b = NewStore();
        var aClaim = await SavedAndClaimed(a);
        await Task.Delay(PastTimeout);
        var bClaim = await b.GetPendingAsync(10, 5);
        bClaim.Should().ContainSingle();

        await a.MarkFailedAsync(aClaim, "slow and failed", maxAttempts: 5);
        await a.MarkPublishedAsync(aClaim);

        var row = await Row(aClaim.Guid);
        row!.Status.Should().Be((int)OutboxStatus.Publishing, "B holds the claim");
        row.ClaimToken.Should().Be(bClaim[0].ClaimToken!.Value);

        await b.MarkPublishedAsync(bClaim[0]);
        await a.MarkFailedAsync(aClaim, "late", maxAttempts: 5);
        (await Row(aClaim.Guid))!.Status.Should().Be((int)OutboxStatus.Published);
    }

    [Fact]
    public async Task Abandoning_an_entry_does_not_overwrite_a_reclaim_made_in_between()
    {
        if (!Ready()) return;
        var a = NewStore();
        var b = NewStore();
        var claim = await SavedAndClaimed(a);
        await Task.Delay(PastTimeout);

        a.BeforeNextConditionalUpdate = async () => (await b.GetPendingAsync(10, maxAttempts: 10)).Should().ContainSingle();
        (await a.GetPendingAsync(10, maxAttempts: 1)).Should().BeEmpty();

        var row = await Row(claim.Guid);
        row!.Status.Should().Be((int)OutboxStatus.Publishing, "B reclaimed it first");
        row.ClaimToken.Should().NotBeNull();
    }

    [Fact]
    public async Task A_stale_entry_past_its_budget_is_abandoned()
    {
        if (!Ready()) return;
        var store = NewStore();
        var claim = await SavedAndClaimed(store);
        await Task.Delay(PastTimeout);

        (await store.GetPendingAsync(10, maxAttempts: 1)).Should().BeEmpty();

        var row = await Row(claim.Guid);
        row!.Status.Should().Be((int)OutboxStatus.Failed);
        row.Attempts.Should().Be(1);
        row.LastError.Should().StartWith("Abandoned");
    }

    [Fact]
    public async Task An_entry_with_no_claim_cannot_be_marked()
    {
        if (!Ready()) return;
        var store = NewStore();
        var entry = Entry();
        await store.SaveAsync(entry);

        await FluentActions.Awaiting(() => store.MarkPublishedAsync(entry)).Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => store.MarkFailedAsync(entry, "x", 5)).Should().ThrowAsync<ArgumentException>();
        (await Row(entry.Guid))!.Status.Should().Be((int)OutboxStatus.Pending);
    }

    // ---- the business transaction ----------------------------------------------------------------------------------

    [Fact]
    public async Task A_rolled_back_business_write_leaves_no_event_where_the_backend_is_transactional()
    {
        if (!Ready()) return;
        var outbox = NewStore();
        var orders = First.GetAsyncStore<OutboxTestOrder>();
        var order = new OutboxTestOrder { Guid = Guid.NewGuid(), Name = "rolled back" };
        var entry = Entry();

        var uow = NewUnitOfWork(First);
        if (uow is null)
        {
            Transactional.Should().BeFalse("a backend with no unit of work cannot be transactional");
            return;
        }
        await using (uow)
        {
            await uow.BeginAsync();
            await orders.CreateAsync(order);
            await outbox.SaveAsync(entry);
            await uow.RollbackAsync();
        }

        var orderAfter = await ((IAsyncReadStore<OutboxTestOrder>)orders).ReadAsync(order.Guid!.Value);
        var entryAfter = await Row(entry.Guid);
        if (Transactional)
        {
            orderAfter.Should().BeNull();
            entryAfter.Should().BeNull("the outbox write was in the business write's transaction");
        }
        else
        {
            entryAfter.Should().NotBeNull("measured: the outbox write is not undone, which is why the backend needs the opt-in");
        }
    }

    [Fact]
    public async Task A_committed_business_write_and_its_event_are_both_kept()
    {
        if (!Ready() || !Transactional) return;
        var outbox = NewStore();
        var orders = First.GetAsyncStore<OutboxTestOrder>();
        var order = new OutboxTestOrder { Guid = Guid.NewGuid(), Name = "committed" };
        var entry = Entry();

        var uow = NewUnitOfWork(First)!;
        await using (uow)
        {
            await uow.BeginAsync();
            await orders.CreateAsync(order);
            await outbox.SaveAsync(entry);
            await uow.CommitAsync();
        }

        (await ((IAsyncReadStore<OutboxTestOrder>)orders).ReadAsync(order.Guid!.Value)).Should().NotBeNull();
        (await NewStore().GetPendingAsync(10, 5)).Should().ContainSingle().Which.Guid.Should().Be(entry.Guid);
    }
}

// ---- offline -------------------------------------------------------------------------------------------------------

/// <summary>InMemory holds no shared storage, so both "processors" are one factory: a single process, which it is.</summary>
public sealed class InMemoryOutboxStoreTests : OutboxStoreContract
{
    private readonly IStoreFactory _factory = Birko.Data.Stores.StoreFactory.Create("InMemory", null, All);
    protected override bool Ready() => true;
    protected override bool Transactional => false;
    protected override IStoreFactory NewFactory() => _factory;
    protected override IUnitOfWork? NewUnitOfWork(IStoreFactory factory) => null;
}

public abstract class SqlOutboxStoreTests : OutboxStoreContract
{
    protected override IUnitOfWork? NewUnitOfWork(IStoreFactory factory)
    {
        var sql = (ISqlStoreFactory)factory;
        return new SqlUnitOfWork(sql.GetConnector(), sql.Settings);
    }

    private static OutboxEntry NewEntry(int minute) => new()
    {
        EventGuid = Guid.NewGuid(), EventType = "OrderPlaced", Payload = "{}", Source = "tests",
        CreatedAt = new DateTime(2026, 12, 1, 10, minute, 0, DateTimeKind.Utc),
    };

    /// <summary>The statements naming the outbox table that <paramref name="work"/> sends, run inside a unit of work.</summary>
    private async Task<List<string>> OutboxStatements(IStoreFactory factory, Func<Task> work)
    {
        var connector = ((ISqlStoreFactory)factory).GetConnector();
        var statements = new List<string>();
        Birko.Data.SQL.Connectors.OnExecute record = sql => { if (sql.Contains("Outbox")) lock (statements) statements.Add(sql); };
        connector.OnExecute += record;
        try
        {
            var uow = NewUnitOfWork(factory)!;
            await using (uow)
            {
                await uow.BeginAsync();
                await work();
                await uow.CommitAsync();
            }
        }
        finally { connector.OnExecute -= record; }
        return statements;
    }

    /// <summary>
    /// TASK-1174: once <c>EnsureSchemaAsync</c> ran outside a transaction, a save inside a unit of work sends its insert
    /// and nothing else. Without it, rule 7 keeps the store from remembering an initialisation done inside the unit of
    /// work, so every save checks the table again.
    /// </summary>
    [Fact]
    public async Task After_EnsureSchema_a_save_in_a_unit_of_work_runs_no_schema_check()
    {
        if (!Ready()) return;
        var factory = NewFactory();
        var store = new FactoryOutboxStore(factory);
        await store.EnsureSchemaAsync();

        var statements = await OutboxStatements(factory, async () =>
        {
            await store.SaveAsync(NewEntry(1));
            await store.SaveAsync(NewEntry(2));
        });

        statements.Should().HaveCount(2, "one insert per save and no schema check; sent: " + string.Join(" || ", statements));
    }

    /// <summary>
    /// TASK-1174 keeps rule 7: an <c>EnsureSchemaAsync</c> that runs inside a caller's transaction is honoured but not
    /// remembered, so a later save still checks the table (more than its insert). Only where schema-ensure joins the
    /// transaction (<c>SupportsTransactionalDdl</c>): on MySQL it runs on its own connection, outside the transaction
    /// (rule 35, TASK-243), so it is remembered there, rightly. Found by CI's live MySQL job on 8fb28ad7.
    /// </summary>
    [Fact]
    public async Task EnsureSchema_inside_a_unit_of_work_is_not_remembered()
    {
        if (!Ready()) return;
        var factory = NewFactory();
        if (!((ISqlStoreFactory)factory).GetConnector().SupportsTransactionalDdl) return;
        var store = new FactoryOutboxStore(factory);
        await OutboxStatements(factory, () => store.EnsureSchemaAsync());

        var statements = await OutboxStatements(factory, () => store.SaveAsync(NewEntry(1)));

        statements.Count.Should().BeGreaterThan(1, "the schema check runs again before the insert; sent: " + string.Join(" || ", statements));
    }

    /// <summary>Whether this provider's bulk create is one statement (PostgreSQL); SQLite's bulk form is a prepared insert
    /// per row inside one transaction, which TASK-1174 accepts as the provider's bulk form.</summary>
    protected virtual bool BulkCreateIsOneStatement => false;

    /// <summary>TASK-1174: a batch is one bulk statement inside a unit of work, not one per entry.</summary>
    [Fact]
    public async Task SaveMany_in_a_unit_of_work_is_one_statement()
    {
        if (!Ready() || !BulkCreateIsOneStatement) return;
        var factory = NewFactory();
        var store = new FactoryOutboxStore(factory);
        await store.EnsureSchemaAsync();

        var statements = await OutboxStatements(factory, () => store.SaveManyAsync(new[] { NewEntry(1), NewEntry(2), NewEntry(3) }));

        statements.Should().ContainSingle("the three entries go in one statement; sent: " + string.Join(" || ", statements));
        (await store.GetPendingAsync(10, 5)).Should().HaveCount(3);
    }
}

public sealed class SqLiteOutboxStoreTests : SqlOutboxStoreTests, IDisposable
{
    private readonly string _dir = TestTempDirectory.Create("task1043-outbox-sqlite");
    protected override bool Ready() => true;
    protected override IStoreFactory NewFactory() => Birko.Data.Stores.StoreFactory.Create("SqLite", Path.Combine(_dir, "outbox.db"), All);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        TestTempDirectory.Delete(_dir);
    }
}

// ---- live ----------------------------------------------------------------------------------------------------------

/// <summary>A live backend: skipped without its variable, failed under <c>BIRKO_REQUIRE_LIVE</c>.</summary>
public static class Live
{
    public static string? Env(string name) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } v ? v : null;

    public static readonly string RunName = "t1043" + Guid.NewGuid().ToString("N")[..12];

    public static bool Ready(string variable, ITestOutputHelper output)
    {
        if (Env(variable) != null) return true;
        if (Env("BIRKO_REQUIRE_LIVE") != null)
            throw new InvalidOperationException($"{variable} is not set but BIRKO_REQUIRE_LIVE is.");
        output.WriteLine($"SKIPPED: {variable} not set.");
        return false;
    }
}

public sealed class PostgreSqlOutboxStoreTests(ITestOutputHelper output) : SqlOutboxStoreTests
{
    protected override bool Ready() => Live.Ready("BIRKO_PG_HOST", output);
    protected override bool BulkCreateIsOneStatement => true;

    protected override IStoreFactory NewFactory() => Birko.Data.Stores.StoreFactory.Create("PostgreSQL",
        $"Host={Live.Env("BIRKO_PG_HOST")};Port={Live.Env("BIRKO_PG_PORT") ?? "5432"};Username={Live.Env("BIRKO_PG_USER") ?? "postgres"};"
        + $"Password={Live.Env("BIRKO_PG_PASSWORD") ?? "postgres"};Database={LiveDatabase.Name("PG")}", All);
}

public sealed class MySqlOutboxStoreTests(ITestOutputHelper output) : SqlOutboxStoreTests
{
    protected override bool Ready() => Live.Ready("BIRKO_MYSQL_HOST", output);

    protected override IStoreFactory NewFactory() => Birko.Data.Stores.StoreFactory.Create("MySQL",
        $"Server={Live.Env("BIRKO_MYSQL_HOST")};Port={Live.Env("BIRKO_MYSQL_PORT") ?? "3306"};User ID={Live.Env("BIRKO_MYSQL_USER") ?? "root"};"
        + $"Password={Live.Env("BIRKO_MYSQL_PASSWORD") ?? "root"};Database={LiveDatabase.Name("MYSQL")}", All);
}

public sealed class MSSqlOutboxStoreTests(ITestOutputHelper output) : SqlOutboxStoreTests
{
    protected override bool Ready() => Live.Ready("BIRKO_MSSQL_HOST", output);

    protected override IStoreFactory NewFactory() => Birko.Data.Stores.StoreFactory.Create("MSSql",
        $"Data Source={Live.Env("BIRKO_MSSQL_HOST")},{Live.Env("BIRKO_MSSQL_PORT") ?? "1433"};Initial Catalog={LiveDatabase.Name("MSSQL")};"
        + $"User ID={Live.Env("BIRKO_MSSQL_USER") ?? "sa"};Password={Live.Env("BIRKO_MSSQL_PASSWORD") ?? "Birko!Passw0rd"};"
        + "Encrypt=False;Trust Server Certificate=True", All);
}

public sealed class MongoDBOutboxStoreTests(ITestOutputHelper output) : OutboxStoreContract
{
    protected override bool Ready() => Live.Ready("BIRKO_MONGO_HOST", output);

    protected override IStoreFactory NewFactory() => Birko.Data.Stores.StoreFactory.Create("MongoDB",
        $"mongodb://{Live.Env("BIRKO_MONGO_HOST")}:{Live.Env("BIRKO_MONGO_PORT") ?? "27017"}/{Live.RunName}", All);

    protected override IUnitOfWork? NewUnitOfWork(IStoreFactory factory)
        => MongoDbUnitOfWork.FromStore((AsyncMongoDBStore<OutboxTestOrder>)factory.GetAsyncStore<OutboxTestOrder>());
}

public sealed class RavenDBOutboxStoreTests(ITestOutputHelper output) : OutboxStoreContract
{
    protected override bool Ready() => Live.Ready("BIRKO_RAVEN_URL", output);

    protected override IStoreFactory NewFactory()
        => Birko.Data.Stores.StoreFactory.Create("RavenDB", $"Url={Live.Env("BIRKO_RAVEN_URL")};Database={Live.RunName}", All);

    protected override IUnitOfWork? NewUnitOfWork(IStoreFactory factory)
        => RavenDbUnitOfWork.FromStore((AsyncRavenDBStore<OutboxTestOrder>)factory.GetAsyncStore<OutboxTestOrder>());
}

public sealed class ElasticSearchOutboxStoreTests(ITestOutputHelper output) : OutboxStoreContract
{
    protected override bool Ready() => Live.Ready("BIRKO_ES_URL", output);
    protected override bool Transactional => false;

    protected override IStoreFactory NewFactory()
        => Birko.Data.Stores.StoreFactory.Create("ElasticSearch", $"Url={Live.Env("BIRKO_ES_URL")};IndexPrefix={Live.RunName}", All);

    protected override IUnitOfWork? NewUnitOfWork(IStoreFactory factory)
        => ElasticSearchUnitOfWork.FromStore((AsyncElasticSearchStore<OutboxTestOrder>)factory.GetAsyncStore<OutboxTestOrder>());
}

/// <summary>
/// Cosmos DB's unit of work is a batch over one partition that a store joins only when handed its context; its stores
/// read no ambient session (unlike MongoDB's and RavenDB's), so it has no unit of work an outbox write could join.
/// </summary>
public sealed class CosmosDBOutboxStoreTests(ITestOutputHelper output) : OutboxStoreContract
{
    protected override bool Ready() => Live.Ready("BIRKO_COSMOS_CONNECTION", output);
    protected override bool Transactional => false;

    protected override IStoreFactory NewFactory()
    {
        var mode = Live.Env("BIRKO_COSMOS_CONNECTION_MODE") is { } m ? $";ConnectionMode={m}" : "";
        return Birko.Data.Stores.StoreFactory.Create("CosmosDB", $"{Live.Env("BIRKO_COSMOS_CONNECTION")!.TrimEnd(';')};Database={Live.RunName}{mode}", All);
    }

    protected override IUnitOfWork? NewUnitOfWork(IStoreFactory factory) => null;
}
