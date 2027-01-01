using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Birko.Data.InMemory.Stores;
using Birko.Data.Models;
using Birko.Data.SQL.PostgreSQL.Stores;
using Birko.Data.SQL.SqLite.Stores;
using Birko.Data.Stores;
using Birko.Data.Sync.Models;
using Birko.Data.Sync.Stores;
using Birko.Data.Sync.Tenant.Providers;
using Birko.Data.Tenant.Models;
using Birko.Tests.Shared;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.Sync.StoreFactory.Tests;

/// <summary>
/// TASK-1179 (CR-M165): tenant sync through <see cref="TenantSyncProvider{TStore, T, TKnowledge}"/> over the REAL
/// <see cref="AsyncSyncKnowledgeStore"/> on a factory, where <c>Birko.Data.Sync.Tenant.Tests</c> uses a test double. The
/// provider keeps tenants apart by qualifying the scope (<c>{scope}@tenant:{guid}</c>); these tests read the stored knowledge
/// rows themselves, so a provider that stopped qualifying the scope would share one tenant's knowledge with another.
/// </summary>
public abstract class TenantSyncOverTheRealStoreContract
{
    protected static readonly Action<StoreProviders> Providers = p => p.AddInMemory().AddSqLite().AddPostgreSQL();
    private static readonly Guid TenantA = Guid.NewGuid();
    private static readonly Guid TenantB = Guid.NewGuid();
    private static readonly DateTime T0 = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);

    public class TenantNote : AbstractModel
    {
        public Guid? TenantGuid { get; set; }
        public string? Name { get; set; }
        public DateTime UpdatedAt { get; set; } = T0;
    }

    protected abstract bool Ready();
    protected abstract IStoreFactory Factory();

    private readonly string _scope = "notes-" + Guid.NewGuid().ToString("N")[..8];

    private static TenantContext ContextFor(Guid tenant)
    {
        var context = new TenantContext();
        context.SetTenant(tenant);
        return context;
    }

    private TenantSyncProvider<AsyncInMemoryStore<TenantNote>, TenantNote, SyncKnowledgeItem> Provider(
        AsyncInMemoryStore<TenantNote> local, AsyncInMemoryStore<TenantNote> remote, Guid tenant)
        => new(local, remote, new AsyncSyncKnowledgeStore(Factory()), ContextFor(tenant));

    private string ScopeOf(Guid tenant) => TenantSyncProvider<AsyncInMemoryStore<TenantNote>, TenantNote, SyncKnowledgeItem>.TenantScope(_scope, tenant);

    /// <summary>The tenant's entity knowledge rows; the scope's last-sync marker (an empty EntityGuid) is read separately.</summary>
    private async Task<SyncKnowledgeItem[]> Knowledge(Guid tenant)
    {
        var scope = ScopeOf(tenant);
        var rows = await ((IAsyncBulkReadStore<SyncKnowledgeItem>)Factory().GetAsyncStore<SyncKnowledgeItem>()).ReadAsync(k => k.Scope == scope);
        return rows.Where(k => k.EntityGuid != Guid.Empty).ToArray();
    }

    private Task<DateTime?> LastSync(Guid tenant) => new AsyncSyncKnowledgeStore(Factory()).GetLastSyncTimeAsync(ScopeOf(tenant), default);

    [Fact]
    public async Task One_tenant_never_reads_or_changes_another_tenants_knowledge_in_the_same_scope()
    {
        if (!Ready()) return;
        var local = new AsyncInMemoryStore<TenantNote>();
        var remote = new AsyncInMemoryStore<TenantNote>();
        var a = new TenantNote { Guid = Guid.NewGuid(), TenantGuid = TenantA, Name = "a" };
        var b = new TenantNote { Guid = Guid.NewGuid(), TenantGuid = TenantB, Name = "b" };
        // An initial sync downloads (SH-M053), so the notes start on the remote side.
        await remote.CreateAsync(a);
        await remote.CreateAsync(b);

        var first = await Provider(local, remote, TenantA).SyncAsync(new SyncOptions { Scope = _scope });
        first.IsInitialSync.Should().BeTrue();
        var aRows = await Knowledge(TenantA);
        aRows.Select(k => k.EntityGuid).Should().Equal(a.Guid!.Value);
        var aLastSync = await LastSync(TenantA);
        aLastSync.Should().NotBeNull();

        var second = await Provider(local, remote, TenantB).SyncAsync(new SyncOptions { Scope = _scope });

        second.IsInitialSync.Should().BeTrue("tenant A's run in the same scope is not tenant B's history");
        (await Knowledge(TenantB)).Select(k => k.EntityGuid).Should().Equal(b.Guid!.Value);
        (await Knowledge(TenantA)).Select(k => (k.EntityGuid, k.LastSyncedAt))
            .Should().Equal(aRows.Select(k => (k.EntityGuid, k.LastSyncedAt)), "tenant B's run changed nothing of tenant A's");
        (await LastSync(TenantA)).Should().Be(aLastSync, "each tenant's last sync time is its own");
    }

    [Fact]
    public async Task The_same_entity_synced_twice_for_one_tenant_keeps_one_knowledge_row()
    {
        if (!Ready()) return;
        var local = new AsyncInMemoryStore<TenantNote>();
        var remote = new AsyncInMemoryStore<TenantNote>();
        var note = new TenantNote { Guid = Guid.NewGuid(), TenantGuid = TenantA, Name = "n" };
        await remote.CreateAsync(note); // the initial sync downloads it
        var provider = Provider(local, remote, TenantA);

        await provider.SyncAsync(new SyncOptions { Scope = _scope });
        note.Name = "n2"; note.UpdatedAt = T0.AddHours(1);
        await remote.UpdateAsync(note);
        var second = await provider.SyncAsync(new SyncOptions { Scope = _scope });

        second.IsInitialSync.Should().BeFalse();
        (await Knowledge(TenantA)).Should().ContainSingle().Which.EntityGuid.Should().Be(note.Guid!.Value);
    }
}

public sealed class InMemoryTenantSyncTests : TenantSyncOverTheRealStoreContract
{
    private readonly IStoreFactory _factory = Birko.Data.Stores.StoreFactory.Create("InMemory", null, Providers);
    protected override bool Ready() => true;
    protected override IStoreFactory Factory() => _factory;
}

public sealed class SqLiteTenantSyncTests : TenantSyncOverTheRealStoreContract, IDisposable
{
    private readonly string _dir = TestTempDirectory.Create("task1179-tenant-sqlite");
    private readonly IStoreFactory _factory;
    public SqLiteTenantSyncTests() => _factory = Birko.Data.Stores.StoreFactory.Create("SqLite", Path.Combine(_dir, "sync.db"), Providers);
    protected override bool Ready() => true;
    protected override IStoreFactory Factory() => _factory;

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        TestTempDirectory.Delete(_dir);
    }
}

/// <summary>
/// Live; the class name carries "PostgreSql" so CI's SQL live job selects it. Its own database (LiveDatabase.Dedicated):
/// PostgreSqlSyncKnowledgeStoreTests drops the knowledge table in its setup and teardown, and running in parallel on the
/// shared run database it dropped this class's table mid-test (rule 61; failed on CI at dab2d0f5, passed alone).
/// </summary>
public sealed class PostgreSqlTenantSyncTests(ITestOutputHelper output) : TenantSyncOverTheRealStoreContract
{
    private static string? Env(string name) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } v ? v : null;
    private static readonly Lazy<IStoreFactory> Shared = new(() => Birko.Data.Stores.StoreFactory.Create("PostgreSQL",
        $"Host={Env("BIRKO_PG_HOST")};Port={Env("BIRKO_PG_PORT") ?? "5432"};Username={Env("BIRKO_PG_USER") ?? "postgres"};"
        + $"Password={Env("BIRKO_PG_PASSWORD") ?? "postgres"};Database={LiveDatabase.Dedicated("PG", "tenantsync")}", Providers));

    protected override IStoreFactory Factory() => Shared.Value;

    protected override bool Ready()
    {
        if (Env("BIRKO_PG_HOST") != null) return true;
        if (Env("BIRKO_REQUIRE_LIVE") != null) throw new InvalidOperationException("BIRKO_PG_HOST is not set but BIRKO_REQUIRE_LIVE is.");
        output.WriteLine("SKIPPED: BIRKO_PG_HOST not set.");
        return false;
    }
}
