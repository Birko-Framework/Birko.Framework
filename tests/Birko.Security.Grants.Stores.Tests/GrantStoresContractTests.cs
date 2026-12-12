using Birko.Data.CosmosDB.Stores;
using Birko.Data.ElasticSearch.Stores;
using Birko.Data.InMemory.Stores;
using Birko.Data.JSON.Stores;
using Birko.Data.MongoDB.Stores;
using Birko.Data.Patterns.IndexManagement;
using Birko.Data.RavenDB.Stores;
using Birko.Data.SQL.MSSql.Stores;
using Birko.Data.SQL.MySQL.Stores;
using Birko.Data.SQL.PostgreSQL.Stores;
using Birko.Data.SQL.SqLite.Stores;
using Birko.Data.Stores;
using Birko.Data.XML.Stores;
using Birko.Security.Grants.Internal;
using Birko.Security.Grants.Models;
using Birko.Security.Grants.Services;
using Birko.Security.Grants.Stores;
using Birko.Tests.Shared;
using Birko.Time;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Security.Grants.Stores.Tests;

/// <summary>
/// TASK-1042 — the grant and invitation stores over each backend's <see cref="IStoreFactory"/>. The claim cases are the
/// ones the deleted <c>Birko.Security.Grants.SQL</c> suite ran on SQLite: single use of an invitation across two
/// instances rests on the backend applying the claim (a guarded filtered update) atomically. "Two instances" are two
/// factory objects over the same storage, as two processes would be. Each test starts from empty stores.
/// </summary>
public abstract class GrantStoresContract : IAsyncLifetime
{
    protected static readonly Action<StoreProviders> All = p => p
        .AddInMemory().AddJson().AddXml().AddSqLite().AddPostgreSQL().AddMySQL().AddMSSql()
        .AddMongoDB().AddElasticSearch().AddRavenDB().AddCosmosDB();

    protected abstract bool Ready();

    /// <summary>A factory over this test's storage; each call a new object, as a second process would hold.</summary>
    protected abstract IStoreFactory NewFactory();

    private IStoreFactory? _first;
    private IStoreFactory? _second;
    protected IStoreFactory First => _first ??= NewFactory();
    protected IStoreFactory Second => _second ??= NewFactory();

    public async Task InitializeAsync()
    {
        if (!Ready()) return;
        await First.GetAsyncStore<ResourceGrant>().DestroyAsync();
        await First.GetAsyncStore<Invitation>().DestroyAsync();
        await GrantStoreIndexes.EnsureAsync(First);
    }

    public async Task DisposeAsync()
    {
        if (!Ready()) return;
        await First.GetAsyncStore<ResourceGrant>().DestroyAsync();
        await First.GetAsyncStore<Invitation>().DestroyAsync();
    }

    private readonly TestDateTimeProvider _clock = new();
    private readonly GrantRoleTable _table = new GrantOptions()
        .DefineRole("owner", "read", "edit", "share").DefineRole("editor", "read", "edit").DefineRole("viewer", "read")
        .ResourceType("doc").Build();
    private readonly Guid _owner = Guid.NewGuid();
    private readonly Guid _doc = Guid.NewGuid();

    /// <summary>Holds every read-by-Guid, so two redemptions both read the invitation before either claims it.</summary>
    private sealed class SlowReadInvitationStore(IStoreFactory factory) : FactoryInvitationStore(factory), IInvitationStore
    {
        public TimeSpan ReadDelay { get; set; }

        /// <summary>TASK-1075: delays this instance's pending-invitation listing (a slow query, as RavenDB's can be).</summary>
        public TimeSpan ListDelay { get; set; }

        /// <summary>TASK-1075: when set, the listing waits until every instance sharing it has listed.</summary>
        public ListingBarrier? Barrier { get; set; }

        async Task<IEnumerable<Invitation>> IInvitationStore.ListPendingForEmailAsync(string normalizedEmail, DateTime now, CancellationToken ct)
        {
            if (ListDelay > TimeSpan.Zero) await Task.Delay(ListDelay, ct);
            var pending = await ReadAsync(i => i.Email == normalizedEmail && i.RedeemedAt == null && i.RevokedAt == null && i.ExpiresAt > now, null, null, null, ct);
            var list = pending.ToList();
            if (Barrier != null) await Barrier.ArriveAndWaitAsync();
            return list;
        }

        public override async Task<Invitation?> ReadAsync(Guid guid, CancellationToken ct = default)
        {
            var invitation = await base.ReadAsync(guid, ct);
            if (ReadDelay > TimeSpan.Zero) await Task.Delay(ReadDelay, ct);
            return invitation;
        }
    }

    /// <summary>TASK-1075: lets every instance finish listing before any of them goes on to redeem.</summary>
    private sealed class ListingBarrier(int parties)
    {
        private int _arrived;
        private readonly TaskCompletionSource _all = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task ArriveAndWaitAsync()
        {
            if (Interlocked.Increment(ref _arrived) == parties) _all.TrySetResult();
            return _all.Task.WaitAsync(TimeSpan.FromSeconds(30));
        }
    }

    /// <summary>Parks the FIRST read-by-Guid until released: a deterministic stale read.</summary>
    private sealed class GatedInvitationStore(IStoreFactory factory) : FactoryInvitationStore(factory)
    {
        private int _reads;
        public TaskCompletionSource FirstReadDone { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool Armed { get; set; }

        public override async Task<Invitation?> ReadAsync(Guid guid, CancellationToken ct = default)
        {
            var invitation = await base.ReadAsync(guid, ct);
            if (Armed && Interlocked.Increment(ref _reads) == 1)
            {
                FirstReadDone.SetResult();
                await Release.Task;
            }
            return invitation;
        }
    }

    /// <summary>One "process": its own factory's stores, its own lock map and services.</summary>
    private GrantSignInService Instance(IStoreFactory factory, IInvitationStore invitations)
    {
        var locks = new KeyedLock();
        var grantStore = new FactoryResourceGrantStore(factory);
        var grants = new GrantService(grantStore, _table, _clock, null, locks);
        return new GrantSignInService(invitations, new InvitationService(invitations, grants, _table, _clock, null, locks),
            new AdminGrantService(grantStore, _clock, null, locks), _clock);
    }

    private async Task<Invitation> InviteAsync(IInvitationStore invitations)
    {
        var grants = new GrantService(new FactoryResourceGrantStore(First), _table, _clock);
        await grants.GrantOwnerOnCreateAsync(_owner, "doc", _doc);
        return (await new InvitationService(invitations, grants, _table, _clock).CreateAsync(_owner, "jana@example.com", "doc", _doc, "editor")).Invitation;
    }

    private async Task<List<ResourceGrant>> EditorsAsync()
        => (await new FactoryResourceGrantStore(First).ReadAsync(null, null, null, null)).Where(g => g.Role == "editor").ToList();

    [Fact]
    public async Task The_grant_service_runs_on_the_stores()
    {
        if (!Ready()) return;
        var service = new GrantService(new FactoryResourceGrantStore(First), _table, new SystemDateTimeProvider());
        var other = Guid.NewGuid();

        await service.GrantOwnerOnCreateAsync(_owner, "doc", _doc);
        await service.GrantAsync(_owner, other, "doc", _doc, "viewer");

        (await service.CanAsync(other, "doc", _doc, "read")).Should().BeTrue();
        (await service.CanAsync(other, "doc", _doc, "edit")).Should().BeFalse();
        (await service.RevokeAsync(_owner, other, "doc", _doc)).Should().BeTrue();
        (await service.CanAsync(other, "doc", _doc, "read")).Should().BeFalse();
    }

    [Fact]
    public async Task An_invitation_is_found_by_its_token_hash_and_by_its_email()
    {
        if (!Ready()) return;
        IInvitationStore invitations = new FactoryInvitationStore(First);
        var invitation = await InviteAsync(invitations);

        (await invitations.GetByTokenHashAsync(invitation.TokenHash))!.Guid.Should().Be(invitation.Guid);
        (await invitations.ListPendingForEmailAsync("jana@example.com", _clock.UtcNow)).Should().ContainSingle();
    }

    /// <summary>
    /// TASK-1046 — a resource's pending invitations, untenanted and in a tenant (the null branch is the one SQL answers
    /// "match nothing" if rendered as a comparison, rule 5), and a link read by its token without redeeming it.
    /// </summary>
    [Fact]
    public async Task A_resources_pending_invitations_are_listed_and_a_link_is_described_without_redeeming_it()
    {
        if (!Ready()) return;
        IInvitationStore invitations = new FactoryInvitationStore(First);
        var grants = new GrantService(new FactoryResourceGrantStore(First), _table, _clock);
        var service = new InvitationService(invitations, grants, _table, _clock);
        var tenant = Guid.NewGuid();
        await grants.GrantOwnerOnCreateAsync(_owner, "doc", _doc);
        await grants.GrantOwnerOnCreateAsync(_owner, "doc", _doc, tenant);
        var plain = await service.CreateAsync(_owner, "plain@example.com", "doc", _doc, "editor");
        await service.CreateAsync(_owner, "tenant@example.com", "doc", _doc, "viewer", tenant);
        var revoked = await service.CreateAsync(_owner, "revoked@example.com", "doc", _doc, "viewer");
        await service.RevokeAsync(_owner, revoked.Invitation.Guid!.Value);

        (await service.ListPendingForResourceAsync("doc", _doc)).Select(e => e.Invitation.Email).Should().Equal("plain@example.com");
        (await service.ListPendingForResourceAsync("doc", _doc, tenant)).Select(e => e.Invitation.Email)
            .Should().BeEquivalentTo("plain@example.com", "tenant@example.com");

        (await service.DescribeAsync(plain.Token))!.State.Should().Be(InvitationState.Pending);
        (await service.DescribeAsync(revoked.Token))!.State.Should().Be(InvitationState.Revoked);
        (await invitations.ReadAsync(plain.Invitation.Guid!.Value))!.RedeemedAt.Should().BeNull();
    }

    [Fact]
    public async Task TwoUsersWithOneEmail_OnTwoInstances_OneGetsTheGrant()
    {
        if (!Ready()) return;
        // TASK-1075: both sign-ins list the invitation before either redeems it, so the race this test is about always
        // happens. Without the barrier a slow listing (RavenDB's, in CI) ran after the other sign-in had redeemed: it found
        // nothing pending, so it neither redeemed nor was refused (correct behaviour, a wrong test), 8 of 80 CI runs. The
        // second listing is slowed on purpose: with it and no barrier the test fails on every backend.
        var barrier = new ListingBarrier(2);
        var one = new SlowReadInvitationStore(First) { ReadDelay = TimeSpan.FromMilliseconds(50), Barrier = barrier };
        var two = new SlowReadInvitationStore(Second) { ReadDelay = TimeSpan.FromMilliseconds(50), ListDelay = TimeSpan.FromMilliseconds(300), Barrier = barrier };
        await InviteAsync(new FactoryInvitationStore(First));

        var results = await Task.WhenAll(
            Instance(First, one).OnSignInAsync(new SignInContext(Guid.NewGuid(), "google", "a", "jana@example.com", true)),
            Instance(Second, two).OnSignInAsync(new SignInContext(Guid.NewGuid(), "github", "b", "jana@example.com", true)));

        results.Sum(r => r.Redeemed.Count).Should().Be(1);
        results.SelectMany(r => r.Skipped).Should().ContainSingle().Which.Code.Should().Be(GrantErrorCodes.InvitationUsed);
        (await EditorsAsync()).Should().ContainSingle()
            .Which.UserGuid.Should().Be(results.Single(r => r.Redeemed.Count == 1).Redeemed.Single().RedeemedBy!.Value);
    }

    [Fact]
    public async Task AStaleRedemption_CannotOverwriteAClaimMadeMeanwhile()
    {
        if (!Ready()) return;
        await InviteAsync(new FactoryInvitationStore(First));
        var gated = new GatedInvitationStore(Second) { Armed = true };
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();

        var stale = Instance(Second, gated).OnSignInAsync(new SignInContext(b, "github", "b", "jana@example.com", true));
        await gated.FirstReadDone.Task;
        var first = await Instance(First, new FactoryInvitationStore(First)).OnSignInAsync(new SignInContext(a, "google", "a", "jana@example.com", true));
        gated.Release.SetResult();
        var late = await stale;

        first.Redeemed.Should().ContainSingle();
        late.Redeemed.Should().BeEmpty();
        late.Skipped.Should().ContainSingle().Which.Code.Should().Be(GrantErrorCodes.InvitationUsed);
        (await EditorsAsync()).Should().ContainSingle().Which.UserGuid.Should().Be(a);
    }

    [Fact]
    public async Task ARevokeAndARedemption_OnTwoInstances_CannotBothSucceed()
    {
        if (!Ready()) return;
        var invitation = await InviteAsync(new FactoryInvitationStore(First));
        var one = new SlowReadInvitationStore(First) { ReadDelay = TimeSpan.FromMilliseconds(50) };
        var two = new SlowReadInvitationStore(Second) { ReadDelay = TimeSpan.FromMilliseconds(50) };
        var revoker = new InvitationService(one, new GrantService(new FactoryResourceGrantStore(First), _table, _clock, null, new KeyedLock()),
            _table, _clock, null, new KeyedLock());
        var user = Guid.NewGuid();

        var revoke = revoker.RevokeAsync(_owner, invitation.Guid!.Value);
        var signIn = Instance(Second, two).OnSignInAsync(new SignInContext(user, "google", "u", "jana@example.com", true));
        await Task.WhenAll(revoke, signIn);

        var stored = (await new FactoryInvitationStore(First).ReadAsync(invitation.Guid!.Value))!;
        (revoke.Result && signIn.Result.Redeemed.Count == 1).Should().BeFalse("the claim admits one of them");
        (stored.RevokedAt != null && stored.RedeemedAt != null).Should().BeFalse();
    }

    [Fact]
    public async Task Ensuring_the_indexes_again_changes_nothing()
    {
        if (!Ready()) return;
        await GrantStoreIndexes.EnsureAsync(First);
    }
}

// ---- offline -------------------------------------------------------------------------------------------------------------


/// <summary>A file-backed backend: a folder (or database file) of its own per test, shared by both instances.</summary>
public abstract class FileGrantStoresTests : GrantStoresContract, IDisposable
{
    private readonly string _dir;
    private readonly string _backend;
    private readonly Func<string, string> _location;

    protected FileGrantStoresTests(string backend, Func<string, string> location)
    {
        _dir = TestTempDirectory.Create("task1042-grants-" + backend.ToLowerInvariant());
        _backend = backend;
        _location = location;
    }

    protected override bool Ready() => true;
    protected override IStoreFactory NewFactory() => Birko.Data.Stores.StoreFactory.Create(_backend, _location(_dir), All);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        TestTempDirectory.Delete(_dir);
    }
}

public sealed class SqLiteGrantStoresTests() : FileGrantStoresTests("SqLite", dir => Path.Combine(dir, "grants.db"));



// ---- live ----------------------------------------------------------------------------------------------------------------

/// <summary>A live backend: skipped without its variable, failed under <c>BIRKO_REQUIRE_LIVE</c>.</summary>
public abstract class LiveGrantStoresTests(ITestOutputHelper output) : GrantStoresContract
{
    protected abstract string Variable { get; }

    protected static string? Env(string name) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } v ? v : null;

    protected static readonly string RunName = "t1042" + Guid.NewGuid().ToString("N")[..12];

    protected override bool Ready()
    {
        if (Env(Variable) != null) return true;
        if (Env("BIRKO_REQUIRE_LIVE") != null)
            throw new InvalidOperationException($"{Variable} is not set but BIRKO_REQUIRE_LIVE is.");
        output.WriteLine($"SKIPPED: {Variable} not set.");
        return false;
    }
}

public sealed class PostgreSqlGrantStoresTests(ITestOutputHelper output) : LiveGrantStoresTests(output)
{
    protected override string Variable => "BIRKO_PG_HOST";

    protected override IStoreFactory NewFactory() => Birko.Data.Stores.StoreFactory.Create("PostgreSQL",
        $"Host={Env("BIRKO_PG_HOST")};Port={Env("BIRKO_PG_PORT") ?? "5432"};Username={Env("BIRKO_PG_USER") ?? "postgres"};"
        + $"Password={Env("BIRKO_PG_PASSWORD") ?? "postgres"};Database={LiveDatabase.Name("PG")}", All);
}

public sealed class MySqlGrantStoresTests(ITestOutputHelper output) : LiveGrantStoresTests(output)
{
    protected override string Variable => "BIRKO_MYSQL_HOST";

    protected override IStoreFactory NewFactory() => Birko.Data.Stores.StoreFactory.Create("MySQL",
        $"Server={Env("BIRKO_MYSQL_HOST")};Port={Env("BIRKO_MYSQL_PORT") ?? "3306"};User ID={Env("BIRKO_MYSQL_USER") ?? "root"};"
        + $"Password={Env("BIRKO_MYSQL_PASSWORD") ?? "root"};Database={LiveDatabase.Name("MYSQL")}", All);
}

public sealed class MSSqlGrantStoresTests(ITestOutputHelper output) : LiveGrantStoresTests(output)
{
    protected override string Variable => "BIRKO_MSSQL_HOST";

    protected override IStoreFactory NewFactory() => Birko.Data.Stores.StoreFactory.Create("MSSql",
        $"Data Source={Env("BIRKO_MSSQL_HOST")},{Env("BIRKO_MSSQL_PORT") ?? "1433"};Initial Catalog={LiveDatabase.Name("MSSQL")};"
        + $"User ID={Env("BIRKO_MSSQL_USER") ?? "sa"};Password={Env("BIRKO_MSSQL_PASSWORD") ?? "Birko!Passw0rd"};"
        + "Encrypt=False;Trust Server Certificate=True", All);
}

public sealed class MongoDBGrantStoresTests(ITestOutputHelper output) : LiveGrantStoresTests(output)
{
    protected override string Variable => "BIRKO_MONGO_HOST";

    protected override IStoreFactory NewFactory() => Birko.Data.Stores.StoreFactory.Create("MongoDB",
        $"mongodb://{Env("BIRKO_MONGO_HOST")}:{Env("BIRKO_MONGO_PORT") ?? "27017"}/{RunName}", All);
}




/// <summary>InMemory holds no shared storage, so both "instances" are one factory: a single process, which it is.</summary>
public sealed class InMemoryGrantStoresTests : GrantStoresContract
{
    private readonly IStoreFactory _factory = Birko.Data.Stores.StoreFactory.Create("InMemory", null, All);
    protected override bool Ready() => true;
    protected override IStoreFactory NewFactory() => _factory;
}

public sealed class RavenDBGrantStoresTests(ITestOutputHelper output) : LiveGrantStoresTests(output)
{
    protected override string Variable => "BIRKO_RAVEN_URL";

    protected override IStoreFactory NewFactory()
        => Birko.Data.Stores.StoreFactory.Create("RavenDB", $"Url={Env("BIRKO_RAVEN_URL")};Database={RunName}", All);
}

public sealed class ElasticSearchGrantStoresTests(ITestOutputHelper output) : LiveGrantStoresTests(output)
{
    protected override string Variable => "BIRKO_ES_URL";

    protected override IStoreFactory NewFactory()
        => Birko.Data.Stores.StoreFactory.Create("ElasticSearch", $"Url={Env("BIRKO_ES_URL")};IndexPrefix={RunName}", All);
}

public sealed class CosmosDBGrantStoresTests(ITestOutputHelper output) : LiveGrantStoresTests(output)
{
    protected override string Variable => "BIRKO_COSMOS_CONNECTION";

    protected override IStoreFactory NewFactory()
    {
        var mode = Env("BIRKO_COSMOS_CONNECTION_MODE") is { } m ? $";ConnectionMode={m}" : "";
        return Birko.Data.Stores.StoreFactory.Create("CosmosDB", $"{Env("BIRKO_COSMOS_CONNECTION")!.TrimEnd(';')};Database={RunName}{mode}", All);
    }
}
