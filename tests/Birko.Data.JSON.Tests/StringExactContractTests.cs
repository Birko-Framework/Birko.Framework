using System;
using Birko.Data.JSON.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;

namespace Birko.Data.JSON.Tests;

/// <summary>TASK-1054's exact string equality contract (<c>tests/Shared/StoreContract</c>) on the JSON store.</summary>
public sealed class JsonStringExactContractTests : StringExactContract, IDisposable
{
    private readonly TempDirs _dirs = new();

    protected override IAsyncBulkStore<StringExactRow> NewStore()
    {
        var store = new AsyncJsonStore<StringExactRow>();
        store.SetSettings(_dirs.NewSettings("birko-json-1054-"));
        return store;
    }

    public void Dispose() => _dirs.Dispose();
}
