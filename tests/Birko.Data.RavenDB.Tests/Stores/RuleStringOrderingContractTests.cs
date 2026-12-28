using System;
using Birko.Data.RavenDB.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;
using Xunit.Abstractions;

namespace Birko.Data.RavenDB.Tests.Stores;

/// <summary>TASK-916's rule string ordering contract on the RavenDB store, live.</summary>
public sealed class RavenRuleStringOrderingContractTests : RuleStringOrderingContract<NullOrderingDoc>, IDisposable
{
    private readonly RavenLive _live;
    public RavenRuleStringOrderingContractTests(ITestOutputHelper output) => _live = new RavenLive(output);
    protected override bool Ready() => _live.Ready();
    protected override string? RefusesInteriorLike => "TASK-915: no RavenDB translation of RuleLikePattern.Matches yet; refused by name";
    protected override string? RefusesCaseInsensitiveMatch => "TASK-1159: RavenDB has no exact OrdinalIgnoreCase match; refused by name (it answered case-sensitively)";
    /// <summary>TASK-916 (measured live, 2026-12-27): no Ordinal string ordering here; it matched nothing silently before.</summary>
    protected override string? RefusesOrdinalStringOrdering => "the RavenDB LINQ provider cannot translate string.CompareOrdinal; refused by name";
    protected override IAsyncBulkStore<NullOrderingDoc> NewAsyncStore() => _live.Track((url, db) => new AsyncRavenDBStore<NullOrderingDoc>(url, db));
    public void Dispose() => _live.Dispose();
}
