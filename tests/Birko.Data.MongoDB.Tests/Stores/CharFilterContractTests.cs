using System;
using Birko.Data.MongoDB.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;
using Xunit.Abstractions;

namespace Birko.Data.MongoDB.Tests.Stores;

/// <summary>TASK-1025's char filter contract (<c>tests/Shared/StoreContract</c>) on MongoDB, live.</summary>
public sealed class MongoCharFilterContractTests : CharFilterContract, IDisposable
{
    private readonly MongoLive _live;

    public MongoCharFilterContractTests(ITestOutputHelper output) => _live = new MongoLive(output);

    protected override bool Ready() => _live.Ready();

    /// <summary>The driver stores a char as its number, so an ordering compares character codes, as C# does.</summary>
    protected override bool OrdersChars => true;

    protected override IAsyncBulkStore<CharFilterRow> NewStore()
    {
        var store = new AsyncMongoDBStore<CharFilterRow>();
        store.SetSettings(_live.NewSettings());
        return store;
    }

    public void Dispose() => _live.Dispose();
}
