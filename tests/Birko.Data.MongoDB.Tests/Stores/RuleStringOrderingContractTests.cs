using System;
using Birko.Data.MongoDB.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;
using Xunit.Abstractions;

namespace Birko.Data.MongoDB.Tests.Stores;

/// <summary>TASK-916's rule string ordering contract on the MongoDB store, live.</summary>
public sealed class MongoRuleStringOrderingContractTests : RuleStringOrderingContract<NullOrderingDoc>, IDisposable
{
    private readonly MongoLive _live;
    public MongoRuleStringOrderingContractTests(ITestOutputHelper output) => _live = new MongoLive(output);
    protected override bool Ready() => _live.Ready();
    protected override string? RefusesInteriorLike => "TASK-915: no MongoDB translation of RuleLikePattern.Matches yet; refused by name";
    protected override string? RefusesCaseInsensitiveMatch => "the MongoDB LINQ provider refuses StringComparison.OrdinalIgnoreCase by name (measured)";
    /// <summary>TASK-916 (measured live, 2026-12-27): no Ordinal string ordering here; it matched nothing silently before.</summary>
    protected override string? RefusesOrdinalStringOrdering => "the MongoDB LINQ provider has no string.CompareOrdinal (measured: ExpressionNotSupportedException); refused by name";
    protected override IAsyncBulkStore<NullOrderingDoc> NewAsyncStore()
    {
        var store = new AsyncMongoDBStore<NullOrderingDoc>();
        store.SetSettings(_live.NewSettings());
        return store;
    }
    public void Dispose() => _live.Dispose();
}
