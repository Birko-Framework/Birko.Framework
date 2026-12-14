using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Birko.Data.InMemory.Stores;
using Birko.Data.Models;
using Birko.Data.Stores;
using Birko.Data.Tenant.Filters;
using Birko.Data.Tenant.Middleware;
using Birko.Data.Tenant.Models;
using Birko.Data.Tenant.Stores;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace Birko.Data.Tenant.Tests;

/// <summary>
/// TASK-185, the low spec-harvest findings in <c>tenant-isolation</c> that still held on 2026-12-14 (SH-L313, SH-L316,
/// SH-L317, SH-L326, SH-L327; SH-L323–L325 are tested in their own projects). The rest were already fixed or refuted.
/// </summary>
public class Task185TenantLowFindingsTests
{
    public class Doc : AbstractModel, ITenant
    {
        public Guid TenantGuid { get; set; }
        public string? TenantName { get; set; }
        public int A { get; set; }
    }

    private static readonly Guid Mine = Guid.Parse("18518518-5185-1851-8518-518518518518");

    private static TenantContext WithTenant()
    {
        var context = new TenantContext();
        context.SetTenant(Mine, "mine");
        return context;
    }

    // ── SH-L313 ──

    /// <summary>SH-L313: a null create through the tenant wrapper threw NullReferenceException from the stamping, where
    /// every store refuses it with ArgumentNullException (TASK-714).</summary>
    [Fact]
    public async Task A_null_create_is_refused_with_ArgumentNullException_sync_and_async()
    {
        var sync = ((IStore<Doc>)new InMemoryStore<Doc>()).AsTenantAware(WithTenant());
        var async = ((IAsyncStore<Doc>)new AsyncInMemoryStore<Doc>()).AsTenantAware(WithTenant());

        var syncCreate = () => sync.Create(null!);
        var asyncCreate = () => async.CreateAsync(null!);

        syncCreate.Should().Throw<ArgumentNullException>();
        await asyncCreate.Should().ThrowAsync<ArgumentNullException>();
    }

    // ── SH-L316 / SH-L317 ──

    /// <summary>SH-L316 (the user's decision): a required tenant that is missing answers 400, not 401 — the request is
    /// malformed, not unauthenticated (rule 65), and the 401 carried no WWW-Authenticate.</summary>
    [Fact]
    public async Task A_missing_required_tenant_answers_400()
    {
        var context = new TenantContext();
        var nextRan = false;
        var mw = new TenantMiddleware(_ => { nextRan = true; return Task.CompletedTask; }, context,
            new TenantMiddlewareOptions { RequireTenant = true });
        var http = new DefaultHttpContext();

        await mw.InvokeAsync(http, context);

        http.Response.StatusCode.Should().Be(StatusCodes.Status400BadRequest);
        nextRan.Should().BeFalse();
    }

    /// <summary>SH-L317: an empty X-Tenant-Name header was returned as the name, so the custom name resolver never ran and a
    /// client could suppress server-side name resolution by sending the header empty.</summary>
    [Fact]
    public async Task An_empty_name_header_still_lets_the_custom_name_resolver_run()
    {
        var context = new TenantContext();
        string? seen = null;
        var mw = new TenantMiddleware(_ => { seen = context.CurrentTenantName; return Task.CompletedTask; }, context,
            new TenantMiddlewareOptions { CustomTenantNameResolver = (_, _) => "from-server" });
        var http = new DefaultHttpContext();
        http.Request.Headers["X-Tenant-Id"] = Mine.ToString();
        http.Request.Headers["X-Tenant-Name"] = "";

        await mw.InvokeAsync(http, context);

        seen.Should().Be("from-server");
    }

    [Fact]
    public async Task A_non_empty_name_header_still_wins_over_the_resolver()
    {
        var context = new TenantContext();
        string? seen = null;
        var mw = new TenantMiddleware(_ => { seen = context.CurrentTenantName; return Task.CompletedTask; }, context,
            new TenantMiddlewareOptions { CustomTenantNameResolver = (_, _) => "from-server" });
        var http = new DefaultHttpContext();
        http.Request.Headers["X-Tenant-Id"] = Mine.ToString();
        http.Request.Headers["X-Tenant-Name"] = "from-header";

        await mw.InvokeAsync(http, context);

        seen.Should().Be("from-header");
    }

    // ── SH-L326 ──

    /// <summary>SH-L326: the predicate closed over the settable TenantGuid, so reassigning it after Filter() returned changed
    /// which tenant the built, not-yet-run predicate matched.</summary>
    [Fact]
    public void A_built_tenant_filter_keeps_the_tenant_it_was_built_with()
    {
        var other = Guid.NewGuid();
        var byTenant = new ModelByTenant<Doc>(Mine);
        var predicate = byTenant.Filter()!.Compile();

        byTenant.TenantGuid = other;

        predicate(new Doc { TenantGuid = Mine }).Should().BeTrue();
        predicate(new Doc { TenantGuid = other }).Should().BeFalse();
    }

    // ── SH-L327 ──

    private sealed class SpySyncStore : InMemoryStore<Doc>
    {
        public int BulkCreates;
        public override void Create(IEnumerable<Doc> data, StoreDataDelegate<Doc>? storeDelegate = null)
        {
            BulkCreates++;
            base.Create(data, storeDelegate);
        }
    }

    private sealed class SpyAsyncStore : AsyncInMemoryStore<Doc>
    {
        public int BulkCreates;
        public override Task CreateAsync(IEnumerable<Doc> data, StoreDataDelegate<Doc>? storeDelegate = null, CancellationToken ct = default)
        {
            BulkCreates++;
            return base.CreateAsync(data, storeDelegate, ct);
        }
    }

    /// <summary>SH-L327: bulk create stamped lazily inside the inner store's enumeration, so a Strict refusal surfaced from
    /// within the inner create, after it had started (and could have opened a batch).</summary>
    [Fact]
    public async Task A_Strict_bulk_create_with_no_tenant_is_refused_before_the_inner_store_starts()
    {
        var syncInner = new SpySyncStore();
        var asyncInner = new SpyAsyncStore();
        var sync = new TenantBulkStoreWrapper<SpySyncStore, Doc>(syncInner, new TenantContext(), TenantIsolationMode.Strict);
        var async = new AsyncTenantBulkStoreWrapper<SpyAsyncStore, Doc>(asyncInner, new TenantContext(), TenantIsolationMode.Strict);

        var syncAct = () => sync.Create(new[] { new Doc(), new Doc() });
        var asyncAct = () => async.CreateAsync(new[] { new Doc(), new Doc() });

        syncAct.Should().Throw<TenantScopeRequiredException>();
        await asyncAct.Should().ThrowAsync<TenantScopeRequiredException>();
        syncInner.BulkCreates.Should().Be(0, "the refusal comes before the inner store is called");
        asyncInner.BulkCreates.Should().Be(0);
    }

    /// <summary>SH-L327: the input is read once and every item is stamped before the inner store sees it, whatever the
    /// inner store does with the sequence.</summary>
    [Fact]
    public async Task A_bulk_create_reads_its_input_once_and_stamps_every_item()
    {
        var reads = 0;
        IEnumerable<Doc> Input() { reads++; yield return new Doc { A = 1 }; yield return new Doc { A = 2 }; }
        var syncInner = new SpySyncStore();
        var sync = new TenantBulkStoreWrapper<SpySyncStore, Doc>(syncInner, WithTenant());

        sync.Create(Input());

        reads.Should().Be(1);
        syncInner.Read(null, null, null, null).Should().OnlyContain(d => d.TenantGuid == Mine).And.HaveCount(2);

        reads = 0;
        var asyncInner = new SpyAsyncStore();
        var async = new AsyncTenantBulkStoreWrapper<SpyAsyncStore, Doc>(asyncInner, WithTenant());
        await async.CreateAsync(Input());
        reads.Should().Be(1);
        (await asyncInner.ReadAsync(null, null, null, null)).Should().OnlyContain(d => d.TenantGuid == Mine).And.HaveCount(2);
    }
}
