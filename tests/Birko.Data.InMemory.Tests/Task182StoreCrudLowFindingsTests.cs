using System;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Birko.Configuration;
using Birko.Data.InMemory.Stores;
using Birko.Data.Stores;
using FluentAssertions;
using Xunit;

namespace Birko.Data.InMemory.Tests;

/// <summary>
/// TASK-182: the low spec-harvest findings in <c>store-crud-contract</c> that were confirmed and fixed. Verdicts for all 19
/// are in SPEC-HARVEST-FINDINGS-2026-07-30.md.
/// </summary>
public class Task182StoreCrudLowFindingsTests
{
    private sealed class EmptyIdSettings : ISettings
    {
        public string GetId() => string.Empty;
        public void LoadFrom(ISettings settings) { }
    }

    /// <summary>A decorator with its own type, so a test can ask for the middle of a chain.</summary>
    private class LayerWrapper : IStore<TestModel>, IStoreWrapper<TestModel>
    {
        private readonly IStore<TestModel> _inner;
        public LayerWrapper(IStore<TestModel> inner) => _inner = inner;
        public object? GetInnerStore() => _inner;
        public TInner? GetInnerStoreAs<TInner>() where TInner : class => _inner as TInner;
        public void Init() => _inner.Init();
        public void Destroy() => _inner.Destroy();
        public long Count(Expression<Func<TestModel, bool>>? filter = null) => _inner.Count(filter);
        public TestModel? Read(Guid guid) => _inner.Read(guid);
        public TestModel? Read(Expression<Func<TestModel, bool>>? filter = null) => _inner.Read(filter);
        public Guid Create(TestModel data, StoreDataDelegate<TestModel>? storeDelegate = null) => _inner.Create(data, storeDelegate);
        public void Update(TestModel data, StoreDataDelegate<TestModel>? storeDelegate = null) => _inner.Update(data, storeDelegate);
        public void Delete(TestModel data) => _inner.Delete(data);
        public TestModel CreateInstance() => _inner.CreateInstance();
        public Guid Save(TestModel data, StoreDataDelegate<TestModel>? storeDelegate = null) => _inner.Save(data, storeDelegate);
    }

    private sealed class MiddleWrapper : LayerWrapper { public MiddleWrapper(IStore<TestModel> inner) : base(inner) { } }

    private sealed class LoopWrapper : IStore<TestModel>, IStoreWrapper
    {
        public object? GetInnerStore() => this;
        public void Init() { }
        public void Destroy() { }
        public long Count(Expression<Func<TestModel, bool>>? filter = null) => 0;
        public TestModel? Read(Guid guid) => null;
        public TestModel? Read(Expression<Func<TestModel, bool>>? filter = null) => null;
        public Guid Create(TestModel data, StoreDataDelegate<TestModel>? storeDelegate = null) => Guid.Empty;
        public void Update(TestModel data, StoreDataDelegate<TestModel>? storeDelegate = null) { }
        public void Delete(TestModel data) { }
        public TestModel CreateInstance() => new();
        public Guid Save(TestModel data, StoreDataDelegate<TestModel>? storeDelegate = null) => Guid.Empty;
    }

    private static PasswordSettings Settings() => new($"t182-{Guid.NewGuid():N}", "db", "p");

    // ── SH-L281 ──

    [Fact]
    public void Settings_whose_id_is_empty_are_refused_rather_than_silently_unapplied()
    {
        var act = () => StoreLocator.GetStore<InMemoryStore<TestModel>, EmptyIdSettings>(new EmptyIdSettings());
        act.Should().Throw<ArgumentException>().WithMessage("*GetId() is empty*");
    }

    // ── SH-L282 ──

    [Fact]
    public void Evict_forgets_a_cached_store_without_destroying_it()
    {
        var settings = Settings();
        var first = StoreLocator.GetStore<InMemoryStore<TestModel>, PasswordSettings>(settings);
        var id = first.Create(new TestModel { Name = "kept" });

        StoreLocator.Evict<InMemoryStore<TestModel>>(settings).Should().BeSameAs(first);
        first.Read(id).Should().NotBeNull("evicting is not Destroy: the data stays");
        StoreLocator.GetStore<InMemoryStore<TestModel>, PasswordSettings>(settings).Should().NotBeSameAs(first);
        StoreLocator.Evict<AsyncInMemoryStore<TestModel>>(Settings()).Should().BeNull();
    }

    // ── SH-L285 ──

    [Fact]
    public void A_decorator_in_the_middle_of_a_chain_is_found_and_both_helpers_agree()
    {
        var innermost = new InMemoryStore<TestModel>();
        var middle = new MiddleWrapper(innermost);
        IStore<TestModel> chain = new LayerWrapper(middle);

        chain.GetUnwrappedStore<TestModel, MiddleWrapper>().Should().BeSameAs(middle);
        chain.IsStoreOfType<TestModel, MiddleWrapper>().Should().BeTrue();
        chain.GetUnwrappedStore<TestModel, InMemoryStore<TestModel>>().Should().BeSameAs(innermost, "a backend is still the innermost store");
        chain.GetUnwrappedStore<TestModel, AsyncInMemoryStore<TestModel>>().Should().BeNull();
        chain.IsStoreOfType<TestModel, AsyncInMemoryStore<TestModel>>().Should().BeFalse();
    }

    [Fact]
    public void A_chain_that_leads_back_to_itself_is_refused_by_both_helpers()
    {
        IStore<TestModel> loop = new LoopWrapper();
        var unwrap = () => loop.GetUnwrappedStore<TestModel, InMemoryStore<TestModel>>();
        unwrap.Should().Throw<InvalidOperationException>().WithMessage("*leads back*");
        var test = () => loop.IsStoreOfType<TestModel, InMemoryStore<TestModel>>();
        test.Should().Throw<InvalidOperationException>().WithMessage("*leads back*");
    }

    // ── SH-L286 (refuted): IBulkStore<T> extends IStore<T>, so the IStore<T> overload unwraps a bulk store with no cast ──

    [Fact]
    public void A_bulk_store_unwraps_through_the_single_entity_overload()
    {
        IBulkStore<TestModel> bulk = new InMemoryStore<TestModel>();
        bulk.GetUnwrappedStore<TestModel, InMemoryStore<TestModel>>().Should().BeSameAs(bulk);
    }

    // ── SH-L295 ──

    [Fact]
    public async Task A_cancelled_bulk_create_stores_nothing()
    {
        var store = new AsyncInMemoryStore<TestModel>();
        using var cts = new CancellationTokenSource();
        var items = Enumerable.Range(0, 3).Select(i => new TestModel { Name = $"n{i}" }).ToList();
        StoreDataDelegate<TestModel> cancelOnFirst = item => { cts.Cancel(); return item; };

        var act = () => store.CreateAsync(items, cancelOnFirst, cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        (await store.CountAsync()).Should().Be(0, "cancellation is observed before anything is stored");
    }

    [Fact]
    public async Task Cancelled_bulk_update_and_delete_write_nothing()
    {
        var store = new AsyncInMemoryStore<TestModel>();
        var item = new TestModel { Name = "a" };
        await store.CreateAsync(new[] { item });
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        item.Name = "b";

        await ((Func<Task>)(() => store.UpdateAsync(new[] { item }, null, cts.Token))).Should().ThrowAsync<OperationCanceledException>();
        await ((Func<Task>)(() => store.DeleteAsync(new[] { item }, cts.Token))).Should().ThrowAsync<OperationCanceledException>();
        (await store.ReadAsync(item.Guid!.Value))!.Name.Should().Be("a");
    }
}

/// <summary>SH-L282: <see cref="StoreLocator.Clear"/> empties a process-wide cache, so it runs alone (rule 61).</summary>
[CollectionDefinition(nameof(StoreLocatorClearCollection), DisableParallelization = true)]
public class StoreLocatorClearCollection { }

[Collection(nameof(StoreLocatorClearCollection))]
public class Task182StoreLocatorClearTests
{
    [Fact]
    public void Clear_forgets_every_cached_store()
    {
        var settings = new PasswordSettings($"t182-clear-{Guid.NewGuid():N}", "db", "p");
        var first = StoreLocator.GetStore<InMemoryStore<TestModel>, PasswordSettings>(settings);

        StoreLocator.Clear();

        StoreLocator.GetStore<InMemoryStore<TestModel>, PasswordSettings>(settings).Should().NotBeSameAs(first);
    }
}

/// <summary>
/// TASK-190 (bulk-filter-operations, portable path): SH-L029, a null update is refused at the entry, not per entity inside
/// the read-modify-save loop; SH-L036, a property with no setter is refused where the update is built.
/// </summary>
public class Task190PortableBulkFilterTests
{
    public class WithComputed : Birko.Data.Models.AbstractModel
    {
        public string? Name { get; set; }
        public string Upper => Name?.ToUpperInvariant() ?? "";
        public int Count { get; }
        public decimal Total { get; }
    }

    [Fact]
    public async Task A_null_update_is_refused_at_the_entry()
    {
        var store = new InMemoryStore<TestModel>();
        store.Create(new TestModel { Name = "a" });
        ((Action)(() => store.Update(x => x.Name == "a", (PropertyUpdate<TestModel>)null!))).Should().Throw<ArgumentNullException>().WithParameterName("updates");
        ((Action)(() => store.UpdateAll((PropertyUpdate<TestModel>)null!))).Should().Throw<ArgumentNullException>();

        var async = new AsyncInMemoryStore<TestModel>();
        await ((Func<Task>)(() => async.UpdateAsync(x => x.Name == "a", (PropertyUpdate<TestModel>)null!))).Should().ThrowAsync<ArgumentNullException>();
        await ((Func<Task>)(() => async.UpdateAllAsync((PropertyUpdate<TestModel>)null!))).Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public void A_property_with_no_setter_is_refused_by_Set_Increment_and_Compute()
    {
        var update = new PropertyUpdate<WithComputed>();
        ((Action)(() => update.Set(x => x.Upper, "X"))).Should().Throw<ArgumentException>().WithMessage("*has none*");
        ((Action)(() => update.Increment(x => x.Count, 1))).Should().Throw<ArgumentException>().WithMessage("*has none*");
        ((Action)(() => update.Compute(x => x.Total, x => x.Total + 1))).Should().Throw<ArgumentException>().WithMessage("*has none*");
        update.Set(x => x.Name, "ok");
    }
}
