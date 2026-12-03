using System;
using Birko.Data.RavenDB.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;
using Xunit.Abstractions;

namespace Birko.Data.RavenDB.Tests.Stores;

/// <summary>TASK-1053's two-column null ordering contract (<c>tests/Shared/StoreContract</c>) on RavenDB, live.</summary>
public sealed class RavenNullPairOrderingContractTests : NullPairOrderingContract, IDisposable
{
    private readonly RavenLive _live;

    public RavenNullPairOrderingContractTests(ITestOutputHelper output) => _live = new RavenLive(output);

    protected override bool Ready() => _live.Ready();

    protected override bool ComparesTwoFields => false;   // a query compares a field with a value, never two fields

    protected override IAsyncBulkStore<NullPairRow> NewStore() => _live.Track((url, db) => new AsyncRavenDBStore<NullPairRow>(url, db));

    public void Dispose() => _live.Dispose();
}
