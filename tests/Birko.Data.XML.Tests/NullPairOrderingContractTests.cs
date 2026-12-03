using System;
using Birko.Data.Stores;
using Birko.Data.XML.Stores;
using Birko.Tests.Shared.StoreContract;

namespace Birko.Data.XML.Tests;

/// <summary>TASK-1053's two-column null ordering contract (<c>tests/Shared/StoreContract</c>) on the XML store.</summary>
public sealed class XmlNullPairOrderingContractTests : NullPairOrderingContract, IDisposable
{
    private readonly TempDirs _dirs = new();

    protected override IAsyncBulkStore<NullPairRow> NewStore()
    {
        var store = new AsyncXmlStore<NullPairRow>();
        store.SetSettings(_dirs.NewSettings());
        return store;
    }

    public void Dispose() => _dirs.Dispose();
}
