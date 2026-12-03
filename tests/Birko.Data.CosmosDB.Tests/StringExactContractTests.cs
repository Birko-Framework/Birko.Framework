using System;
using Birko.Data.CosmosDB.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;
using Xunit.Abstractions;

namespace Birko.Data.CosmosDB.Tests;

/// <summary>TASK-1054's exact string equality contract (<c>tests/Shared/StoreContract</c>) on Cosmos DB, live.</summary>
public sealed class CosmosStringExactContractTests : StringExactContract, IDisposable
{
    private readonly CosmosLive _live;

    public CosmosStringExactContractTests(ITestOutputHelper output) => _live = new CosmosLive(output);

    protected override bool Ready() => _live.Ready();

    protected override IAsyncBulkStore<StringExactRow> NewStore()
    {
        var (conn, db, settings) = _live.Next();
        return new AsyncCosmosDBStore<StringExactRow>(conn, db, null, settings);
    }

    public void Dispose() => _live.Dispose();
}
