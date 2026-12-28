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
    /// <summary>TASK-1159 (measured live): OrdinalIgnoreCase is refused by name (it was answered case-sensitively); a string Contains has no RavenDB form either.</summary>
    protected override string? RefusesStringMethod(string method, StringComparison comparison)
        => comparison == StringComparison.OrdinalIgnoreCase ? "RavenDB has no exact OrdinalIgnoreCase match"
         : method == "Contains" ? "the RavenDB client cannot translate a string Contains" : null;

    protected override IAsyncBulkStore<StringExactRow> NewStore() => _live.Track((url, db) => new AsyncRavenDBStore<StringExactRow>(url, db));

    public void Dispose() => _live.Dispose();
}
