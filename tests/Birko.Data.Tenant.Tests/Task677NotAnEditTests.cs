using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.Patterns.Decorators;
using Birko.Data.Patterns.Models;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.SqLite;
using Birko.Data.SQL.SqLite.Stores;
using Birko.Data.Stores;
using Birko.Data.Tenant.Models;
using Birko.Data.Tenant.Stores;
using Birko.Time;
using FluentAssertions;
using Xunit;

namespace Birko.Data.Tenant.Tests;

/// <summary>
/// TASK-677 — a write that is not an edit (Symbio TASK-814's redirect hit counter) leaves <c>UpdatedBy</c> /
/// <c>UpdatedAt</c> as they were, while still going through tenant scoping and soft delete. Three ways to say so (the
/// user's decision): <see cref="NotAuditedFieldAttribute"/> on the column, <see cref="PropertyUpdate{T}.NotAnEdit"/> on
/// the update, and an <see cref="AuditSuppression"/> scope. The chain is tenant → soft delete → timestamp → audit over a
/// native SQLite store, async and sync. An ordinary update, and one that also sets an ordinary column, is still stamped.
/// </summary>
public class Task677NotAnEditTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"birko-tenant-677-{Guid.NewGuid():N}");

    public void Dispose() => TestTempDirectory.Delete(_root);

    [Table("T677Redirects")]
    public class Redirect : AbstractModel, ITenant, ISoftDeletable, ITimestamped, IAuditable
    {
        public Guid TenantGuid { get; set; }
        public string? TenantName { get; set; }
        public string Name { get; set; } = string.Empty;
        [NotAuditedField]
        public int HitCount { get; set; }
        public int Score { get; set; }
        public DateTime? DeletedAt { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public DateTime? PrevUpdatedAt { get; set; }
        public Guid? CreatedBy { get; set; }
        public Guid? UpdatedBy { get; set; }
    }

    private sealed class Clock : IDateTimeProvider
    {
        public DateTime UtcNow { get; set; }
        public DateTimeOffset OffsetUtcNow => new(UtcNow);
        public DateOnly Today => DateOnly.FromDateTime(UtcNow);
    }

    private sealed class Auditor : IAuditContext
    {
        public Guid? CurrentUserGuid { get; set; }
    }

    private static readonly Guid Ours = Guid.NewGuid();
    private static readonly Guid Theirs = Guid.NewGuid();
    private static readonly Guid Editor = Guid.NewGuid();
    private static readonly DateTime Edited = new(2026, 11, 1, 9, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Now = new(2026, 11, 28, 12, 0, 0, DateTimeKind.Utc);

    private static TenantContext Tenant()
    {
        var ctx = new TenantContext();
        ctx.SetTenant(Ours, "Ours");
        return ctx;
    }

    private sealed record Fixture(AsyncSQLiteStore<Redirect> Store, Redirect Mine, Redirect Foreign, Redirect Deleted, Clock Clock, Auditor Auditor);

    private async Task<Fixture> Seeded()
    {
        var file = $"t677-{Guid.NewGuid():N}.db";
        ((SqLiteConnector)new SqLiteSqlStoreFactory(new SqLiteSettings(_root, file)).GetConnector()).CreateTable(new[] { typeof(Redirect) });
        var store = new AsyncSQLiteStore<Redirect>();
        store.SetSettings(new SqLiteSettings(_root, file));
        Redirect Row(Guid tenant, DateTime? deletedAt = null) => new()
        {
            Guid = Guid.NewGuid(), TenantGuid = tenant, TenantName = "t", Name = "r", DeletedAt = deletedAt,
            CreatedAt = Edited, UpdatedAt = Edited, CreatedBy = Editor, UpdatedBy = Editor,
        };
        var fixture = new Fixture(store, Row(Ours), Row(Theirs), Row(Ours, Edited), new Clock { UtcNow = Now }, new Auditor { CurrentUserGuid = null });
        foreach (var row in new[] { fixture.Mine, fixture.Foreign, fixture.Deleted }) await store.CreateAsync(row);
        return fixture;
    }

    private static IAsyncBulkStore<Redirect> AsyncChain(Fixture f)
        => new AsyncTenantBulkStoreWrapper<IAsyncBulkStore<Redirect>, Redirect>(
            new AsyncSoftDeleteBulkStoreWrapper<IAsyncBulkStore<Redirect>, Redirect>(
                new AsyncTimestampBulkStoreWrapper<IAsyncBulkStore<Redirect>, Redirect>(
                    new AsyncAuditBulkStoreWrapper<AsyncSQLiteStore<Redirect>, Redirect>(f.Store, f.Auditor), f.Clock), f.Clock),
            Tenant());

    private static async Task<Redirect> Stored(Fixture f, Redirect row) => (await f.Store.ReadAsync(x => x.Guid == row.Guid)).Single();

    private static async Task ShouldBeUnstamped(Fixture f, string because)
    {
        var mine = await Stored(f, f.Mine);
        mine.UpdatedBy.Should().Be(Editor, because);
        mine.UpdatedAt.Should().Be(Edited, because);
    }

    private static async Task ShouldBeStamped(Fixture f, string because)
    {
        var mine = await Stored(f, f.Mine);
        mine.UpdatedBy.Should().BeNull(because + " (the anonymous caller)");
        mine.UpdatedAt.Should().Be(Now, because);
    }

    /// <summary>The tenant and soft-delete decorators still scope the write: neither the other tenant's row nor a deleted one moves.</summary>
    private static async Task OnlyMineMoved(Fixture f)
    {
        (await Stored(f, f.Foreign)).HitCount.Should().Be(0, "another tenant's row is outside the update");
        (await Stored(f, f.Foreign)).Score.Should().Be(0);
        (await Stored(f, f.Deleted)).HitCount.Should().Be(0, "a soft-deleted row is outside the update");
        (await Stored(f, f.Deleted)).Score.Should().Be(0);
    }

    // ── the attribute ─────────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task An_increment_of_a_NotAuditedField_column_is_not_stamped()
    {
        var f = await Seeded();
        await AsyncChain(f).UpdateAsync(x => x.Name == "r", new PropertyUpdate<Redirect>().Increment(x => x.HitCount, 1));

        (await Stored(f, f.Mine)).HitCount.Should().Be(1, "the counter itself moves");
        await ShouldBeUnstamped(f, "a hit is not an edit");
        await OnlyMineMoved(f);
    }

    [Fact]
    public async Task An_update_that_also_sets_an_ordinary_column_is_stamped()
    {
        var f = await Seeded();
        await AsyncChain(f).UpdateAsync(x => x.Name == "r",
            new PropertyUpdate<Redirect>().Increment(x => x.HitCount, 1).Increment(x => x.Score, 1));

        await ShouldBeStamped(f, "Score is an ordinary column");
    }

    // ── the flag ──────────────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task An_update_marked_NotAnEdit_is_not_stamped()
    {
        var f = await Seeded();
        await AsyncChain(f).UpdateAsync(x => x.Name == "r", new PropertyUpdate<Redirect>().Increment(x => x.Score, 5).NotAnEdit());

        (await Stored(f, f.Mine)).Score.Should().Be(5);
        await ShouldBeUnstamped(f, "the update says it is not an edit");
        await OnlyMineMoved(f);
    }

    [Fact]
    public async Task An_ordinary_update_is_stamped()
    {
        var f = await Seeded();
        await AsyncChain(f).UpdateAsync(x => x.Name == "r", new PropertyUpdate<Redirect>().Increment(x => x.Score, 5));

        (await Stored(f, f.Mine)).Score.Should().Be(5);
        await ShouldBeStamped(f, "an ordinary update is an edit");
    }

    [Fact]
    public void NotAnEdit_survives_the_decorators_clone()
        => new PropertyUpdate<Redirect>().Increment(x => x.Score, 1).NotAnEdit().Clone().IsNotAnEdit.Should().BeTrue();

    // ── the scope ─────────────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Inside_a_suppression_scope_no_update_is_stamped_and_after_it_one_is()
    {
        var f = await Seeded();
        var chain = AsyncChain(f);

        using (AuditSuppression.Begin())
        {
            await chain.UpdateAsync(x => x.Name == "r", new PropertyUpdate<Redirect>().Increment(x => x.Score, 1));
            await chain.UpdateAsync(x => x.Name == "r", item => item.Score += 1);
            var mine = await Stored(f, f.Mine);
            mine.Name = "renamed";
            await chain.UpdateAsync(mine);
            AuditSuppression.IsActive.Should().BeTrue();
        }

        var after = await Stored(f, f.Mine);
        after.Score.Should().Be(2);
        after.Name.Should().Be("renamed");
        await ShouldBeUnstamped(f, "the PropertyUpdate, the Action<T> and the entity update were all inside the scope");
        (await Stored(f, f.Mine)).PrevUpdatedAt.Should().BeNull("nothing stamped, so nothing moved into PrevUpdatedAt");
        await OnlyMineMoved(f);
        AuditSuppression.IsActive.Should().BeFalse();

        await chain.UpdateAsync(x => x.Name == "renamed", new PropertyUpdate<Redirect>().Increment(x => x.Score, 1));
        await ShouldBeStamped(f, "the scope has ended");
    }

    [Fact]
    public async Task A_create_inside_the_scope_is_still_stamped()
    {
        var f = await Seeded();
        var created = new Redirect { Guid = Guid.NewGuid(), Name = "new" };
        using (AuditSuppression.Begin())
        {
            await AsyncChain(f).CreateAsync(created);
        }
        (await Stored(f, created)).CreatedAt.Should().Be(Now, "a create is not an edit to protect");
    }

    [Fact]
    public void Scopes_nest_and_a_double_dispose_ends_one()
    {
        var outer = AuditSuppression.Begin();
        var inner = AuditSuppression.Begin();
        inner.Dispose();
        inner.Dispose();
        AuditSuppression.IsActive.Should().BeTrue("the outer scope is still open");
        outer.Dispose();
        AuditSuppression.IsActive.Should().BeFalse();
    }

    // ── the sync chain ────────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task The_sync_chain_honours_all_three()
    {
        var f = await Seeded();
        var store = new SQLiteStore<Redirect>();
        store.SetSettings(new SqLiteSettings(_root, ((SqLiteSettings)f.Store.Connector!.Settings).Name!));
        var chain = new TenantBulkStoreWrapper<IBulkStore<Redirect>, Redirect>(
            new SoftDeleteBulkStoreWrapper<IBulkStore<Redirect>, Redirect>(
                new TimestampBulkStoreWrapper<IBulkStore<Redirect>, Redirect>(
                    new AuditBulkStoreWrapper<SQLiteStore<Redirect>, Redirect>(store, f.Auditor), f.Clock), f.Clock),
            Tenant());

        chain.Update(x => x.Name == "r", new PropertyUpdate<Redirect>().Increment(x => x.HitCount, 1));
        chain.Update(x => x.Name == "r", new PropertyUpdate<Redirect>().Increment(x => x.Score, 1).NotAnEdit());
        using (AuditSuppression.Begin())
        {
            chain.Update(x => x.Name == "r", item => item.Score += 1);
        }

        var mine = await Stored(f, f.Mine);
        mine.HitCount.Should().Be(1);
        mine.Score.Should().Be(2);
        await ShouldBeUnstamped(f, "the attribute, the flag and the scope, sync");
        await OnlyMineMoved(f);

        chain.Update(x => x.Name == "r", new PropertyUpdate<Redirect>().Increment(x => x.Score, 1));
        await ShouldBeStamped(f, "an ordinary sync update is an edit");
    }
}
