using System;
using Birko.Data.RavenDB.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;
using Xunit.Abstractions;

namespace Birko.Data.RavenDB.Tests.Stores;

/// <summary>TASK-1025's char filter contract (<c>tests/Shared/StoreContract</c>) on RavenDB, live.</summary>
public sealed class RavenCharFilterContractTests : CharFilterContract, IDisposable
{
    private readonly RavenLive _live;

    public RavenCharFilterContractTests(ITestOutputHelper output) => _live = new RavenLive(output);

    protected override bool Ready() => _live.Ready();

    protected override bool OrdersChars => false;

    protected override bool ComparesTwoFields => false;   // RQL compares a field with a value, never two fields

    protected override IAsyncBulkStore<CharFilterRow> NewStore() => _live.Track((url, db) => new AsyncRavenDBStore<CharFilterRow>(url, db));

    public void Dispose() => _live.Dispose();
}
