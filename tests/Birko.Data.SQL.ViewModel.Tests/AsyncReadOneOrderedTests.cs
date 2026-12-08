using System;
using System.Linq.Expressions;
using System.Threading.Tasks;
using Birko.Data.Filters;
using Birko.Data.InMemory.Stores;
using Birko.Data.Models;
using Birko.Data.Repositories;
using Birko.Data.Stores;
using Birko.Data.Tenant.Models;
using Birko.Data.Tenant.Stores;
using FluentAssertions;
using Xunit;

namespace Birko.Data.SQL.ViewModel.Tests;

/// <summary>
/// TASK-146 (the user's decision): the async repository gets the ordered single read its sync twin has,
/// <c>ReadOneAsync(filter, orderBy, ct)</c>, reading through the decorator chain. The sync defect (SH-H036, TASK-125) was
/// an ordered read built on <c>repository.Connector</c>, which unwraps every decorator and so returned another tenant's
/// row. These are the same two-tenant assertions as <see cref="ReadOneDecoratorBypassTests"/>, on the async side.
/// </summary>
public class AsyncReadOneOrderedTests
{
    public class Doc : AbstractModel, ITenant
    {
        public Guid TenantGuid { get; set; }
        public string? TenantName { get; set; }
        public string? Name { get; set; }
    }

    public class DocViewModel : ILoadable<Doc>
    {
        public Guid? Guid { get; set; }
        public Guid TenantGuid { get; set; }
        public string? Name { get; set; }

        public void LoadFrom(Doc model)
        {
            Guid = model.Guid;
            TenantGuid = model.TenantGuid;
            Name = model.Name;
        }
    }

    private class DocRepository : AbstractAsyncViewModelRepository<DocViewModel, Doc>
    {
        public DocRepository(IAsyncStore<Doc> store) : base(store) { }

        protected override void MapToModel(DocViewModel source, Doc target)
        {
            target.Guid = source.Guid;
            target.TenantGuid = source.TenantGuid;
            target.Name = source.Name;
        }
    }

    private sealed class NameIs : IFilter<Doc>
    {
        private readonly string _name;
        public NameIs(string name) => _name = name;
        public Expression<Func<Doc, bool>> Filter() => d => d.Name == _name;
    }

    /// "a" and "b" exist in both tenants, so an unscoped ordered read returns a plausible row from the wrong tenant;
    /// "theirs-only" exists only in the other tenant. The other tenant's rows are created first.
    private static async Task<(AsyncInMemoryStore<Doc> inner, TenantContext ctx, Guid mine)> TwoTenants()
    {
        var inner = new AsyncInMemoryStore<Doc>();
        var mine = Guid.NewGuid();
        var theirs = Guid.NewGuid();
        await inner.CreateAsync(new Doc { Guid = Guid.NewGuid(), TenantGuid = theirs, Name = "a" });
        await inner.CreateAsync(new Doc { Guid = Guid.NewGuid(), TenantGuid = theirs, Name = "theirs-only" });
        await inner.CreateAsync(new Doc { Guid = Guid.NewGuid(), TenantGuid = mine, Name = "b" });
        await inner.CreateAsync(new Doc { Guid = Guid.NewGuid(), TenantGuid = mine, Name = "a" });
        await inner.CreateAsync(new Doc { Guid = Guid.NewGuid(), TenantGuid = theirs, Name = "b" });
        // The tenant is NOT set here: TenantContext keeps it in an AsyncLocal, and a value set inside an async method
        // does not flow back to its caller. Each test sets it itself (InScope).
        return (inner, new TenantContext(), mine);
    }

    private static void InScope(TenantContext ctx, Guid tenant) => ctx.SetTenant(tenant);

    [Fact]
    public async Task An_ordered_read_through_the_tenant_bulk_wrapper_is_ordered_and_tenant_scoped()
    {
        var (inner, ctx, mine) = await TwoTenants();
        InScope(ctx, mine);
        var repo = new DocRepository(new AsyncTenantBulkStoreWrapper<AsyncInMemoryStore<Doc>, Doc>(inner, ctx));

        var first = await repo.ReadOneAsync(null, OrderBy<Doc>.By(d => d.Name!));
        var last = await repo.ReadOneAsync(null, OrderBy<Doc>.ByDescending(d => d.Name!));

        first!.Name.Should().Be("a");
        first.TenantGuid.Should().Be(mine, "the ordering must not widen the read past the tenant");
        last!.Name.Should().Be("b");
        last.TenantGuid.Should().Be(mine);
        (await repo.ReadOneAsync(new NameIs("theirs-only"), OrderBy<Doc>.By(d => d.Name!)))
            .Should().BeNull("the row exists, but not in this tenant");
    }

    [Fact]
    public async Task Without_a_bulk_wrapper_the_ordering_degrades_but_the_read_stays_tenant_scoped()
    {
        // CONTRACT PIN with a documented limitation: AsyncTenantStoreWrapper is not an IAsyncBulkReadStore, so the
        // ordering cannot pass through it. Correct-but-unordered beats ordered-but-cross-tenant.
        var (inner, ctx, mine) = await TwoTenants();
        InScope(ctx, mine);
        var repo = new DocRepository(new AsyncTenantStoreWrapper<AsyncInMemoryStore<Doc>, Doc>(inner, ctx));

        var result = await repo.ReadOneAsync(null, OrderBy<Doc>.ByDescending(d => d.Name!));

        result.Should().NotBeNull();
        result!.TenantGuid.Should().Be(mine);
        (await repo.ReadOneAsync(new NameIs("theirs-only"), OrderBy<Doc>.By(d => d.Name!))).Should().BeNull();
    }

    [Fact]
    public async Task Ordering_is_honoured_on_an_undecorated_bulk_store()
    {
        var store = new AsyncInMemoryStore<Doc>();
        await store.CreateAsync(new Doc { Guid = Guid.NewGuid(), Name = "b" });
        await store.CreateAsync(new Doc { Guid = Guid.NewGuid(), Name = "a" });
        var repo = new DocRepository(store);

        (await repo.ReadOneAsync(null, OrderBy<Doc>.By(d => d.Name!)))!.Name.Should().Be("a");
        (await repo.ReadOneAsync(null, OrderBy<Doc>.ByDescending(d => d.Name!)))!.Name.Should().Be("b");
        (await repo.ReadOneAsync(new NameIs("missing"), OrderBy<Doc>.By(d => d.Name!))).Should().BeNull();
    }
}
