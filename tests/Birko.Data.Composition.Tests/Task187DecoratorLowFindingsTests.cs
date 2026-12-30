using System;
using System.Threading.Tasks;
using Birko.Data.Composition;
using Birko.Data.InMemory.Stores;
using Birko.Data.Models;
using Birko.Data.Patterns.Concurrency;
using Birko.Data.Patterns.Decorators;
using Birko.Data.Patterns.Models;
using Birko.Data.Stores;
using Birko.Data.Tenant.Models;
using Birko.Data.Tenant.Stores;
using Birko.Time;
using FluentAssertions;
using Xunit;

namespace Birko.Data.Composition.Tests;

/// <summary>
/// TASK-187: the low spec-harvest findings in <c>store-decorator-composition</c> fixed here. Verdicts for all 13 are in
/// SPEC-HARVEST-FINDINGS-2026-07-30.md.
/// </summary>
public class Task187DecoratorLowFindingsTests
{
    public class TenantModel : AbstractModel, ITenant { public Guid TenantGuid { get; set; } public string? TenantName { get; set; } }
    public class Stamped : AbstractModel, ITimestamped
    {
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public DateTime? PrevUpdatedAt { get; set; }
    }
    public class Versioned : AbstractModel, IVersioned { public long Version { get; set; } }

    // ── SH-L302 / SH-L303 ──

    [Fact]
    public void Build_refuses_a_null_raw_store_by_name()
    {
        var act = () => StoreWrapperBuilder.Build<Stamped>(null!);
        act.Should().Throw<ArgumentNullException>().WithParameterName("rawStore");
    }

    [Fact]
    public void A_tenant_factory_that_returns_null_is_refused_at_the_build()
    {
        var act = () => StoreWrapperBuilder.Build<TenantModel>(new AsyncInMemoryStore<TenantModel>(),
            tenantContext: new TenantContext(), tenantWrapperFactory: (_, _) => null!);
        act.Should().Throw<InvalidOperationException>().WithMessage("*tenantWrapperFactory returned null*");
    }

    // ── SH-L301 ──

    [Fact]
    public void The_versioned_wrappers_expose_their_inner_store_like_every_other_decorator()
    {
        var inner = new InMemoryStore<Versioned>();
        IStore<Versioned> sync = new VersionedStoreWrapper<Versioned>(inner);
        ((IStoreWrapper<Versioned>)sync).GetInnerStoreAs<InMemoryStore<Versioned>>().Should().BeSameAs(inner);

        var asyncInner = new AsyncInMemoryStore<Versioned>();
        var async = new AsyncVersionedStoreWrapper<Versioned>(asyncInner);
        ((IStoreWrapper<Versioned>)async).GetInnerStoreAs<AsyncInMemoryStore<Versioned>>().Should().BeSameAs(asyncInner);
    }

    // ── SH-L305 ──

    [Fact]
    public async Task The_bulk_timestamp_and_audit_filter_overloads_refuse_null_at_the_boundary()
    {
        var timestamp = new AsyncTimestampBulkStoreWrapper<AsyncInMemoryStore<Stamped>, Stamped>(new AsyncInMemoryStore<Stamped>(), new SystemDateTimeProvider());
        await ((Func<Task>)(() => timestamp.UpdateAsync(x => x.Guid != null, (Action<Stamped>)null!))).Should().ThrowAsync<ArgumentNullException>();
        await ((Func<Task>)(() => timestamp.UpdateAsync(x => x.Guid != null, (PropertyUpdate<Stamped>)null!))).Should().ThrowAsync<ArgumentNullException>();
        var sync = new TimestampBulkStoreWrapper<InMemoryStore<Stamped>, Stamped>(new InMemoryStore<Stamped>(), new SystemDateTimeProvider());
        ((Action)(() => sync.Update(x => x.Guid != null, (Action<Stamped>)null!))).Should().Throw<ArgumentNullException>();
    }

    // ── SH-L307 ──

    [Fact]
    public async Task A_slug_search_gives_up_after_its_cap_and_observes_cancellation()
    {
        var never = () => SlugGenerator.EnsureUnique("widget", _ => true);
        never.Should().Throw<InvalidOperationException>().WithMessage($"*after {SlugGenerator.MaxAttempts} attempts*");

        using var cts = new System.Threading.CancellationTokenSource();
        var calls = 0;
        var cancelled = () => SlugGenerator.EnsureUniqueAsync("widget", _ => { if (++calls == 3) cts.Cancel(); return Task.FromResult(true); }, ct: cts.Token);
        await cancelled.Should().ThrowAsync<OperationCanceledException>();
        calls.Should().Be(3);
    }

    // ── SH-L311 ──

    [Fact]
    public void The_test_clock_reads_a_whole_value_while_another_thread_advances_it()
    {
        var clock = new TestDateTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var start = clock.OffsetUtcNow;
        var writer = Task.Run(() => { for (var i = 0; i < 100_000; i++) clock.Advance(TimeSpan.FromTicks(1)); });
        while (!writer.IsCompleted)
        {
            var read = clock.OffsetUtcNow;
            read.Offset.Should().Be(TimeSpan.Zero);
            read.Should().BeOnOrAfter(start);
        }
        clock.OffsetUtcNow.Should().Be(start.AddTicks(100_000));
    }

    // ── SH-L300 (the user's decision: PrevUpdatedAt is the stored UpdatedAt) ──

    private sealed class FixedClock : IDateTimeProvider
    {
        public DateTime UtcNow { get; set; } = new(2026, 12, 30, 10, 0, 0, DateTimeKind.Utc);
        public DateTimeOffset OffsetUtcNow => new(UtcNow);
        public DateOnly Today => DateOnly.FromDateTime(UtcNow);
    }

    [Fact]
    public async Task PrevUpdatedAt_is_the_stored_UpdatedAt_not_the_callers_copy()
    {
        var clock = new FixedClock();
        var store = new AsyncTimestampBulkStoreWrapper<AsyncInMemoryStore<Stamped>, Stamped>(new AsyncInMemoryStore<Stamped>(), clock);
        var id = await store.CreateAsync(new Stamped());
        var created = clock.UtcNow;
        clock.UtcNow = created.AddHours(1);

        var fromDto = new Stamped { Guid = id };   // UpdatedAt never set, as from a DTO
        await store.UpdateAsync(fromDto);
        fromDto.PrevUpdatedAt.Should().Be(created, "the stored UpdatedAt, not 0001-01-01");

        clock.UtcNow = created.AddHours(2);
        var stale = new Stamped { Guid = id, UpdatedAt = created.AddYears(-1) };
        await store.UpdateAsync(new[] { stale });
        stale.PrevUpdatedAt.Should().Be(created.AddHours(1), "the stored UpdatedAt, not the stale copy's");

        var sync = new TimestampStoreWrapper<InMemoryStore<Stamped>, Stamped>(new InMemoryStore<Stamped>(), clock);
        var sid = sync.Create(new Stamped());
        var at = clock.UtcNow;
        clock.UtcNow = at.AddHours(1);
        var dto = new Stamped { Guid = sid };
        sync.Update(dto);
        dto.PrevUpdatedAt.Should().Be(at);
    }

    // ── SH-L308 (the user's decision: an explicit scope) ──

    public class Audited : AbstractModel, IAuditable { public Guid? CreatedBy { get; set; } public Guid? UpdatedBy { get; set; } }
    private sealed class User : IAuditContext { public Guid? CurrentUserGuid { get; set; } }

    [Fact]
    public async Task A_system_principal_is_kept_only_inside_the_principal_scope()
    {
        var system = Guid.NewGuid();
        var user = new User();   // nobody authenticated
        var store = new AsyncAuditBulkStoreWrapper<AsyncInMemoryStore<Audited>, Audited>(new AsyncInMemoryStore<Audited>(), user);

        var outside = new Audited { CreatedBy = system, UpdatedBy = system };
        await store.CreateAsync(outside);
        (outside.CreatedBy, outside.UpdatedBy).Should().Be(((Guid?)null, (Guid?)null), "outside the scope an anonymous write cannot choose its CreatedBy");

        using (AuditPrincipalScope.Begin())
        {
            var inside = new Audited { CreatedBy = system, UpdatedBy = system };
            await store.CreateAsync(inside);
            (inside.CreatedBy, inside.UpdatedBy).Should().Be(((Guid?)system, (Guid?)system));

            user.CurrentUserGuid = Guid.NewGuid();
            var unset = new Audited();
            await store.CreateAsync(unset);
            unset.CreatedBy.Should().Be(user.CurrentUserGuid, "a value left null is stamped as always");

            await store.UpdateAsync(x => x.Guid == inside.Guid, item => { });
            (await store.ReadAsync(inside.Guid!.Value))!.UpdatedBy.Should().Be(user.CurrentUserGuid,
                "a filtered action that did not set UpdatedBy is stamped: the stored value is not the caller's");
        }
    }

    // ── SH-L309 (the user's decision: a separate import scope) ──

    [Fact]
    public async Task An_import_keeps_the_source_times_on_create_and_only_inside_its_scope()
    {
        var clock = new FixedClock();
        var store = new AsyncTimestampBulkStoreWrapper<AsyncInMemoryStore<Stamped>, Stamped>(new AsyncInMemoryStore<Stamped>(), clock);
        var source = new DateTime(2019, 3, 1, 8, 0, 0, DateTimeKind.Utc);

        var plain = new Stamped { CreatedAt = source };
        await store.CreateAsync(plain);
        plain.CreatedAt.Should().Be(clock.UtcNow, "outside the scope a create is stamped");

        using (TimestampImportScope.Begin())
        {
            var imported = new Stamped { CreatedAt = source, UpdatedAt = source.AddDays(1) };
            await store.CreateAsync(new[] { imported });
            (imported.CreatedAt, imported.UpdatedAt).Should().Be((source, source.AddDays(1)));

            var noTimes = new Stamped();
            await store.CreateAsync(noTimes);
            noTimes.CreatedAt.Should().Be(clock.UtcNow, "a time left at its default is stamped");
        }
        using (AuditSuppression.Begin())
        {
            var suppressed = new Stamped { CreatedAt = source };
            await store.CreateAsync(suppressed);
            suppressed.CreatedAt.Should().Be(clock.UtcNow, "AuditSuppression still stamps creates (the 2026-11-28 decision)");
        }
    }
}
