using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.Repositories;
using FluentAssertions;
using Xunit;

namespace Birko.Tests.Shared.StoreContract;

/// <summary>
/// The row TASK-032's contract stores. <see cref="Note"/> is a column the view model does not map, so an update through
/// the view model must keep it. No SQL attribute, so the document stores can link it; a SQL provider's tests register
/// its table (<see cref="ViewModelCrudContract.TableName"/>).
/// </summary>
public class ViewModelCrudRow : AbstractModel
{
    public string Name { get; set; } = string.Empty;

    public int Qty { get; set; }

    public string Note { get; set; } = string.Empty;
}

/// <summary>The view model: a partial projection of <see cref="ViewModelCrudRow"/> (no <c>Note</c>).</summary>
public class ViewModelCrudView : ILoadable<ViewModelCrudRow>
{
    public Guid? Guid { get; set; }

    public string Name { get; set; } = string.Empty;

    public int Qty { get; set; }

    public void LoadFrom(ViewModelCrudRow data)
    {
        Guid = data.Guid;
        Name = data.Name;
        Qty = data.Qty;
    }
}

/// <summary>
/// TASK-032 — create, read, update, delete, count and a paged read through a backend's own ViewModel repository, on
/// the real store. Before it, each backend's ViewModel suite checked only construction and store unwrapping, so a
/// repository whose round-trip lost a field on one backend had nothing to fail.
/// <para>Shared source, linked into each backend's ViewModel test project, which supplies a repository over a fresh,
/// empty store whose <c>MapToModel</c> calls <see cref="Map"/>.</para>
/// </summary>
public abstract class ViewModelCrudContract
{
    /// <summary>The table a SQL provider's tests register for <see cref="ViewModelCrudRow"/>.</summary>
    public const string TableName = "T032ViewModelCrudRows";

    /// <summary>The mapping every backend's repository uses: the view model's fields, never <c>Note</c>.</summary>
    public static void Map(ViewModelCrudView source, ViewModelCrudRow target)
    {
        target.Guid = source.Guid;
        target.Name = source.Name;
        target.Qty = source.Qty;
    }

    /// <summary>An expression as a repository filter (<c>CountAsync</c> takes an <see cref="Birko.Data.Filters.IFilter{TModel}"/>).</summary>
    private sealed class Where : Birko.Data.Filters.IFilter<ViewModelCrudRow>
    {
        private readonly System.Linq.Expressions.Expression<Func<ViewModelCrudRow, bool>> _filter;
        public Where(System.Linq.Expressions.Expression<Func<ViewModelCrudRow, bool>> filter) => _filter = filter;
        public System.Linq.Expressions.Expression<Func<ViewModelCrudRow, bool>>? Filter() => _filter;
    }

    protected virtual bool Ready() => true;

    /// <summary>A repository over a fresh, empty store.</summary>
    protected abstract AbstractAsyncBulkViewModelRepository<ViewModelCrudView, ViewModelCrudRow> NewRepository();

    /// <summary>Makes the writes so far visible to a query (Elasticsearch's refresh); nothing elsewhere.</summary>
    protected virtual Task Settle() => Task.CompletedTask;

    private static async Task<List<ViewModelCrudView>> All(AbstractAsyncBulkViewModelRepository<ViewModelCrudView, ViewModelCrudRow> repo,
        System.Linq.Expressions.Expression<Func<ViewModelCrudRow, bool>>? filter = null, int? limit = null, int? offset = null)
    {
        var list = new List<ViewModelCrudView>();
        await foreach (var v in repo.ReadAsync(filter, limit, offset)) list.Add(v);
        return list;
    }

    [Fact]
    public async Task Create_then_read_returns_the_view_with_its_new_identity()
    {
        if (!Ready()) return;
        var repo = NewRepository();
        var view = new ViewModelCrudView { Name = "Chair", Qty = 4 };

        var guid = await repo.CreateAsync(view);
        await Settle();

        guid.Should().NotBe(Guid.Empty);
        view.Guid.Should().Be(guid, "the created view carries the identity the store assigned");
        var read = (await All(repo, x => x.Guid == guid)).Should().ContainSingle().Subject;
        read.Should().BeEquivalentTo(new ViewModelCrudView { Guid = guid, Name = "Chair", Qty = 4 });
    }

    [Fact]
    public async Task Update_changes_the_mapped_fields_and_keeps_the_unmapped_column()
    {
        if (!Ready()) return;
        var repo = NewRepository();
        var view = new ViewModelCrudView { Name = "Desk", Qty = 1 };
        var guid = await repo.CreateAsync(view, item => { item.Note = "kept"; return item; });
        await Settle();

        view.Name = "Desk XL";
        view.Qty = 2;
        await repo.UpdateAsync(view);
        await Settle();

        var read = (await All(repo, x => x.Guid == guid)).Should().ContainSingle().Subject;
        read.Name.Should().Be("Desk XL");
        read.Qty.Should().Be(2);
        (await repo.CountAsync(new Where(x => x.Guid == guid && x.Note == "kept")))
            .Should().Be(1, "a view model cannot map Note, so an update must not blank it");
    }

    [Fact]
    public async Task Delete_removes_the_row_and_only_that_row()
    {
        if (!Ready()) return;
        var repo = NewRepository();
        var keep = new ViewModelCrudView { Name = "Keep", Qty = 1 };
        var drop = new ViewModelCrudView { Name = "Drop", Qty = 2 };
        await repo.CreateAsync(keep);
        await repo.CreateAsync(drop);
        await Settle();

        await repo.DeleteAsync(drop);
        await Settle();

        (await All(repo)).Select(v => v.Name).Should().BeEquivalentTo(new[] { "Keep" });
        (await repo.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task A_paged_read_is_a_stable_window_of_the_whole()
    {
        if (!Ready()) return;
        var repo = NewRepository();
        for (var i = 1; i <= 5; i++) await repo.CreateAsync(new ViewModelCrudView { Name = $"Row {i}", Qty = i });
        await Settle();

        var whole = (await All(repo, null, limit: 5, offset: 0)).Select(v => v.Guid).ToList();
        var page = (await All(repo, null, limit: 2, offset: 2)).Select(v => v.Guid).ToList();

        whole.Should().HaveCount(5);
        page.Should().Equal(whole.Skip(2).Take(2), "a paged read is ordered, so the window is the same rows each time");
    }

    [Fact]
    public async Task A_filtered_read_and_count_agree()
    {
        if (!Ready()) return;
        var repo = NewRepository();
        for (var i = 1; i <= 4; i++) await repo.CreateAsync(new ViewModelCrudView { Name = $"Row {i}", Qty = i });
        await Settle();

        (await All(repo, x => x.Qty >= 3)).Select(v => v.Qty).Should().BeEquivalentTo(new[] { 3, 4 });
        (await repo.CountAsync(new Where(x => x.Qty >= 3))).Should().Be(2);
    }
}
