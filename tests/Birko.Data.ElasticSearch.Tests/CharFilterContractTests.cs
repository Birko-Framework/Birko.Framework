using System;
using System.Threading.Tasks;
using Birko.Data.ElasticSearch.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;
using Xunit.Abstractions;

namespace Birko.Data.ElasticSearch.Tests;

/// <summary>TASK-1025's char filter contract (<c>tests/Shared/StoreContract</c>) on Elasticsearch, live.</summary>
public sealed class ElasticCharFilterContractTests : CharFilterContract, IDisposable
{
    private readonly ElasticLive _live;

    public ElasticCharFilterContractTests(ITestOutputHelper output) => _live = new ElasticLive(output);

    protected override bool Ready() => _live.Ready();

    protected override Task Settle()
    {
        ElasticLive.Refresh();
        return Task.CompletedTask;
    }

    protected override bool OrdersChars => false;

    protected override bool ComparesTwoFields => false;   // SH-M126: no field-to-field comparison, of any type

    protected override IAsyncBulkStore<CharFilterRow> NewStore()
    {
        var store = new AsyncElasticSearchStore<CharFilterRow>();
        store.SetSettings(_live.NewSettings());
        return store;
    }

    public void Dispose() => _live.Dispose();
}
