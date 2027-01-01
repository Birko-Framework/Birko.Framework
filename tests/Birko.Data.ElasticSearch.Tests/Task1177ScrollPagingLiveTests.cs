using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Birko.Data.ElasticSearch.Stores;
using Birko.Data.Models;
using Birko.Data.Stores;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.ElasticSearch.Tests;

public class PagedDoc : AbstractModel
{
    public int N { get; set; }
}

/// <summary>
/// TASK-1177 (CR-M089): <c>ReadStreamAsync</c> past <c>max_result_window</c> (10000), live. An index of 10050 documents ordered
/// by N; a read with no limit and windows before, across and past the boundary must each return exactly the expected
/// documents in order. Gated on BIRKO_ES_URL. One index serves every case (seeding 10050 documents is the slow part).
/// </summary>
public sealed class Task1177ScrollPagingLiveTests : IDisposable
{
    private const int Total = 10050;
    private readonly ElasticLive _live;
    public Task1177ScrollPagingLiveTests(ITestOutputHelper output) => _live = new ElasticLive(output);
    public void Dispose() => _live.Dispose();

    private static async Task<List<int>> Read(AsyncElasticSearchStore<PagedDoc> store, int? limit, int? offset)
    {
        var result = new List<int>();
        await foreach (var doc in store.ReadStreamAsync((System.Linq.Expressions.Expression<Func<PagedDoc, bool>>?)null, OrderBy<PagedDoc>.By(x => x.N), limit, offset))
            result.Add(doc.N);
        return result;
    }

    private static IEnumerable<int> Range(int from, int count) => Enumerable.Range(from, count);

    [Fact]
    public async Task Reads_across_the_result_window_return_exactly_the_requested_documents()
    {
        if (!_live.Ready()) return;
        var store = new AsyncElasticSearchStore<PagedDoc>();
        store.SetSettings(_live.NewSettings());
        foreach (var chunk in Enumerable.Range(0, Total).Chunk(1000))
            await store.CreateAsync(chunk.Select(n => new PagedDoc { N = n }).ToList());
        ElasticLive.Refresh();

        (await Read(store, null, null)).Should().Equal(Range(0, Total), "a read with no limit returns every document, past 10000");
        (await Read(store, 10, 20)).Should().Equal(Range(20, 10), "a window well inside the result window");
        (await Read(store, 20, 9990)).Should().Equal(Range(9990, 20), "a window across the boundary");
        (await Read(store, 10, 10000)).Should().Equal(Range(10000, 10), "a window starting at the boundary");
        (await Read(store, 100, 10040)).Should().Equal(Range(10040, 10), "a window running past the last document");
        (await Read(store, null, 10030)).Should().Equal(Range(10030, 20), "an offset past the boundary with no limit");
    }
}
