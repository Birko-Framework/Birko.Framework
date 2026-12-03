using System;
using System.Threading.Tasks;
using Birko.Data.ElasticSearch.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;
using Xunit.Abstractions;

namespace Birko.Data.ElasticSearch.Tests;

/// <summary>TASK-1053's two-column null ordering contract (<c>tests/Shared/StoreContract</c>) on Elasticsearch, live.</summary>
public sealed class ElasticNullPairOrderingContractTests : NullPairOrderingContract, IDisposable
{
    private readonly ElasticLive _live;

    public ElasticNullPairOrderingContractTests(ITestOutputHelper output) => _live = new ElasticLive(output);

    protected override bool Ready() => _live.Ready();

    protected override bool ComparesTwoFields => false;   // a query compares a field with a value, never two fields

    protected override Task Settle()
    {
        ElasticLive.Refresh();
        return Task.CompletedTask;
    }

    protected override IAsyncBulkStore<NullPairRow> NewStore()
    {
        var store = new AsyncElasticSearchStore<NullPairRow>();
        store.SetSettings(_live.NewSettings());
        return store;
    }

    public void Dispose() => _live.Dispose();
}
