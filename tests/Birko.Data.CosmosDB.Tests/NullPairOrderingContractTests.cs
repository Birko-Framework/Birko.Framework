using System;
using Birko.Data.CosmosDB.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;
using Xunit.Abstractions;

namespace Birko.Data.CosmosDB.Tests;

/// <summary>TASK-1053's two-column null ordering contract (<c>tests/Shared/StoreContract</c>) on Cosmos DB, live.</summary>
public sealed class CosmosNullPairOrderingContractTests : NullPairOrderingContract, IDisposable
{
    private readonly CosmosLive _live;

    public CosmosNullPairOrderingContractTests(ITestOutputHelper output) => _live = new CosmosLive(output);

    protected override bool Ready() => _live.Ready();

    protected override IAsyncBulkStore<NullPairRow> NewStore()
    {
        var (conn, db, settings) = _live.Next();
        return new AsyncCosmosDBStore<NullPairRow>(conn, db, null, settings);
    }

    public void Dispose() => _live.Dispose();
}
