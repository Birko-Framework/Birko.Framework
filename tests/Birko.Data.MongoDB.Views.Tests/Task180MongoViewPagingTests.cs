using System; using System.Collections.Generic; using System.Linq; using System.Threading; using System.Threading.Tasks; using FluentAssertions; using Xunit;
using Birko.Data.Views; using Birko.Data.MongoDB.Views; using MongoDB.Driver;
namespace Birko.Data.MongoDB.Views.Tests;
/// <summary>TASK-180: SH-L358, L359 — answered before any I/O, so no server is needed.</summary>
public class Task180MongoViewPagingTests
{
    private static IMongoDatabase Db() => new MongoClient("mongodb://127.0.0.1:1/?serverSelectionTimeoutMS=200").GetDatabase("t180");

    [Fact] // SH-L359
    public async Task EnsureAsync_observes_a_cancelled_token()
    {
        using var cts = new CancellationTokenSource(); cts.Cancel();
        var def = new ViewDefinitionBuilder<Totals>().From<Order>().Sum<Order, decimal>(o => o.Total, v => v.Sum).Build();
        await ((Func<Task>)(() => new MongoViewManager(Db()).EnsureAsync(def, cts.Token))).Should().ThrowAsync<OperationCanceledException>();
    }
    [Fact] // SH-L358
    public async Task A_zero_limit_is_no_rows_and_negative_paging_is_refused()
    {
        var def = new ViewDefinitionBuilder<Totals>().From<Order>().Sum<Order, decimal>(o => o.Total, v => v.Sum).Build();
        var store = new MongoViewStore<Totals>(Db(), def);
        (await store.QueryAsync(limit: 0)).Should().BeEmpty();
        await ((Func<Task>)(() => store.QueryAsync(offset: -1))).Should().ThrowAsync<ArgumentOutOfRangeException>().WithParameterName("offset");
        await ((Func<Task>)(() => store.QueryAsync(limit: -1))).Should().ThrowAsync<ArgumentOutOfRangeException>().WithParameterName("limit");
    }
    public class Order { public decimal Total { get; set; } }
    public class Totals { public decimal Sum { get; set; } }
}
