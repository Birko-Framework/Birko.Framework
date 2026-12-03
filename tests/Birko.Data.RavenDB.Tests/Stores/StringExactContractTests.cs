using System;
using Birko.Data.RavenDB.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;
using Xunit.Abstractions;

namespace Birko.Data.RavenDB.Tests.Stores;

/// <summary>TASK-1054's exact string equality contract (<c>tests/Shared/StoreContract</c>) on RavenDB, live.</summary>
public sealed class RavenStringExactContractTests : StringExactContract, IDisposable
{
    private readonly RavenLive _live;

    public RavenStringExactContractTests(ITestOutputHelper output) => _live = new RavenLive(output);

    protected override bool Ready() => _live.Ready();

    protected override IAsyncBulkStore<StringExactRow> NewStore() => _live.Track((url, db) => new AsyncRavenDBStore<StringExactRow>(url, db));

    public void Dispose() => _live.Dispose();
}
