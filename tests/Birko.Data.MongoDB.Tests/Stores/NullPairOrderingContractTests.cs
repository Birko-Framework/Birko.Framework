using System;
using Birko.Data.MongoDB.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;
using Xunit.Abstractions;

namespace Birko.Data.MongoDB.Tests.Stores;

/// <summary>TASK-1053's two-column null ordering contract (<c>tests/Shared/StoreContract</c>) on MongoDB, live.</summary>
public sealed class MongoNullPairOrderingContractTests : NullPairOrderingContract, IDisposable
{
    private readonly MongoLive _live;

    public MongoNullPairOrderingContractTests(ITestOutputHelper output) => _live = new MongoLive(output);

    protected override bool Ready() => _live.Ready();

    protected override IAsyncBulkStore<NullPairRow> NewStore()
    {
        var store = new AsyncMongoDBStore<NullPairRow>();
        store.SetSettings(_live.NewSettings());
        return store;
    }

    public void Dispose() => _live.Dispose();
}
