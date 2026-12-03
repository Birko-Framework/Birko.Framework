using System;
using System.Threading.Tasks;
using Birko.Data.ElasticSearch.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;
using Xunit.Abstractions;

namespace Birko.Data.ElasticSearch.Tests;

/// <summary>TASK-1054's exact string equality contract (<c>tests/Shared/StoreContract</c>) on Elasticsearch, live.</summary>
public sealed class ElasticStringExactContractTests : StringExactContract, IDisposable
{
    private readonly ElasticLive _live;

    public ElasticStringExactContractTests(ITestOutputHelper output) => _live = new ElasticLive(output);

    protected override bool Ready() => _live.Ready();

    protected override Task Settle()
    {
        ElasticLive.Refresh();
        return Task.CompletedTask;
    }

    protected override IAsyncBulkStore<StringExactRow> NewStore()
    {
        var store = new AsyncElasticSearchStore<StringExactRow>();
        store.SetSettings(_live.NewSettings());
        return store;
    }

    public void Dispose() => _live.Dispose();
}
