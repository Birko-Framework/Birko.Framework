using System;
using Birko.Data.JSON.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;

namespace Birko.Data.JSON.Tests;

/// <summary>TASK-1053's two-column null ordering contract (<c>tests/Shared/StoreContract</c>) on the JSON store.</summary>
public sealed class JsonNullPairOrderingContractTests : NullPairOrderingContract, IDisposable
{
    private readonly TempDirs _dirs = new();

    protected override IAsyncBulkStore<NullPairRow> NewStore()
    {
        var store = new AsyncJsonStore<NullPairRow>();
        store.SetSettings(_dirs.NewSettings("birko-json-1053-"));
        return store;
    }

    public void Dispose() => _dirs.Dispose();
}
