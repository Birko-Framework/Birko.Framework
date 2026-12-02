using Birko.Data.SQL.SqLite.Stores;
using Birko.Data.Stores;
using Birko.Security.Grants.Models;
using Birko.Security.Grants.Services;
using Birko.Security.Grants.Stores;
using Birko.Tests.Shared;
using Birko.Time;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Birko.Security.Grants.Stores.Tests;

/// <summary>
/// TASK-1042 — a database the deleted <c>Birko.Security.Grants.SQL</c> package wrote (Presenter's shape: both tables, the
/// three lookup indexes, the token hash as an inline <c>UNIQUE</c>), read and written through the factory stores.
/// <c>Fixtures/LegacySqLiteGrantsDatabase.sql</c> was dumped from that package's own stores before it was deleted.
/// </summary>
public sealed class LegacySqlGrantsTableTests : IDisposable
{
    private readonly string _dir = TestTempDirectory.Create("task1042-legacy");

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        TestTempDirectory.Delete(_dir);
    }

    private IStoreFactory Factory()
    {
        var db = Path.Combine(_dir, "grants.db");
        using (var c = new SqliteConnection($"Data Source={db}"))
        {
            c.Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "LegacySqLiteGrantsDatabase.sql"));
            cmd.ExecuteNonQuery();
        }
        return Birko.Data.Stores.StoreFactory.Create("SqLite", db, p => p.AddSqLite());
    }

    [Fact]
    public async Task The_rows_read_as_they_are_and_the_service_works_on_them()
    {
        var factory = Factory();
        await GrantStoreIndexes.EnsureAsync(factory);
        IResourceGrantStore grants = new FactoryResourceGrantStore(factory);
        IInvitationStore invitations = new FactoryInvitationStore(factory);
        var owner = Guid.Parse("11111111-0000-0000-0000-000000000001");
        var deck = Guid.Parse("dddddddd-0000-0000-0000-000000000001");

        (await grants.ListForUserAsync(owner, "deck", null)).Should().ContainSingle().Which.Role.Should().Be("owner");
        (await invitations.GetByTokenHashAsync("ABCDEF0123456789"))!.Email.Should().Be("jana@example.com");

        var table = new GrantOptions().DefineRole("owner", "read", "edit", "share").DefineRole("viewer", "read").ResourceType("deck").Build();
        var service = new GrantService(grants, table, new SystemDateTimeProvider());
        var other = Guid.NewGuid();
        await service.GrantAsync(owner, other, "deck", deck, "viewer");
        (await service.CanAsync(other, "deck", deck, "read")).Should().BeTrue();
    }

    [Fact]
    public async Task The_token_hash_stays_unique()
    {
        var factory = Factory();
        await GrantStoreIndexes.EnsureAsync(factory);
        var duplicate = new Invitation
        {
            Guid = Guid.NewGuid(), Email = "x@example.com", ResourceType = "deck", Role = "viewer", TokenHash = "ABCDEF0123456789",
            InvitedBy = Guid.NewGuid(), CreatedAt = DateTime.UtcNow, ExpiresAt = DateTime.UtcNow.AddDays(1),
        };

        await FluentActions.Awaiting(() => new FactoryInvitationStore(factory).CreateAsync(duplicate)).Should().ThrowAsync<Exception>();
    }
}
