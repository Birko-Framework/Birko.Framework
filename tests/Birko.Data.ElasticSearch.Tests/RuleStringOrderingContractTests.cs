using System;
using Birko.Data.ElasticSearch.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;
using Xunit.Abstractions;

namespace Birko.Data.ElasticSearch.Tests;

/// <summary>TASK-916's rule string ordering contract on the Elasticsearch store, live.</summary>
public sealed class ElasticRuleStringOrderingContractTests : RuleStringOrderingContract<NullOrderingDoc>, IDisposable
{
    private readonly ElasticLive _live;
    public ElasticRuleStringOrderingContractTests(ITestOutputHelper output) => _live = new ElasticLive(output);
    protected override bool Ready() => _live.Ready();
    protected override string? RefusesInteriorLike => "TASK-915: no Elasticsearch translation of RuleLikePattern.Matches yet; refused by name";
    protected override string? KnownCaseInsensitiveGap => "TASK-1159 (measured): StartsWith/Contains with OrdinalIgnoreCase is answered case-sensitively";
    /// <summary>TASK-916 (measured live, 2026-12-27): no Ordinal string ordering here; it matched nothing silently before.</summary>
    protected override string? RefusesOrdinalStringOrdering => "the filter translator has no string.CompareOrdinal; refused by name";
    protected override void Settle() => ElasticLive.Refresh();
    protected override IAsyncBulkStore<NullOrderingDoc> NewAsyncStore()
    {
        var store = new AsyncElasticSearchStore<NullOrderingDoc>();
        store.SetSettings(_live.NewSettings());
        return store;
    }
    public void Dispose() => _live.Dispose();
}
