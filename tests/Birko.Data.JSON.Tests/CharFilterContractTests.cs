using System;
using Birko.Data.JSON.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;

namespace Birko.Data.JSON.Tests;

/// <summary>TASK-1025's char filter contract (<c>tests/Shared/StoreContract</c>) on the JSON store.</summary>
public sealed class JsonCharFilterContractTests : CharFilterContract, IDisposable
{
    private readonly TempDirs _dirs = new();

    protected override bool OrdersChars => true;   // it runs the compiled delegate

    protected override IAsyncBulkStore<CharFilterRow> NewStore()
    {
        var store = new AsyncJsonStore<CharFilterRow>();
        store.SetSettings(_dirs.NewSettings("birko-json-1025-"));
        return store;
    }

    public void Dispose() => _dirs.Dispose();
}
