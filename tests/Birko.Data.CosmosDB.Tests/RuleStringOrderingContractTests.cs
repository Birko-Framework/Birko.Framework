using System;
using Birko.Data.CosmosDB.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;
using Xunit.Abstractions;

namespace Birko.Data.CosmosDB.Tests;

/// <summary>TASK-916's rule string ordering contract on the Cosmos DB store, live.</summary>
public sealed class CosmosRuleStringOrderingContractTests : RuleStringOrderingContract<NullOrderingDoc>, IDisposable
{
    private readonly CosmosLive _live;
    public CosmosRuleStringOrderingContractTests(ITestOutputHelper output) => _live = new CosmosLive(output);
    protected override bool Ready() => _live.Ready();
    protected override string? RefusesInteriorLike => "TASK-915: the Cosmos LINQ provider refuses RuleLikePattern.Matches (DocumentQueryException naming it, measured)";
    protected override IAsyncBulkStore<NullOrderingDoc> NewAsyncStore()
    {
        var (conn, db, settings) = _live.Next();
        return new AsyncCosmosDBStore<NullOrderingDoc>(conn, db, null, settings);
    }
    public void Dispose() => _live.Dispose();
}
