using System;
using Birko.Data.CosmosDB.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;
using Xunit.Abstractions;

namespace Birko.Data.CosmosDB.Tests;

/// <summary>TASK-1025's char filter contract (<c>tests/Shared/StoreContract</c>) on Cosmos DB, live.</summary>
public sealed class CosmosCharFilterContractTests : CharFilterContract, IDisposable
{
    private readonly CosmosLive _live;

    public CosmosCharFilterContractTests(ITestOutputHelper output) => _live = new CosmosLive(output);

    protected override bool Ready() => _live.Ready();

    protected override bool OrdersChars => false;

    protected override IAsyncBulkStore<CharFilterRow> NewStore()
    {
        var (conn, db, settings) = _live.Next();
        return new AsyncCosmosDBStore<CharFilterRow>(conn, db, null, settings);
    }

    public void Dispose() => _live.Dispose();
}
