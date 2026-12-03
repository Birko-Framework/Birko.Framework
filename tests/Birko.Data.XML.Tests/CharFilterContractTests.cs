using System;
using Birko.Data.Stores;
using Birko.Data.XML.Stores;
using Birko.Tests.Shared.StoreContract;

namespace Birko.Data.XML.Tests;

/// <summary>TASK-1025's char filter contract (<c>tests/Shared/StoreContract</c>) on the XML store.</summary>
public sealed class XmlCharFilterContractTests : CharFilterContract, IDisposable
{
    private readonly TempDirs _dirs = new();

    protected override bool OrdersChars => true;   // it runs the compiled delegate

    protected override IAsyncBulkStore<CharFilterRow> NewStore()
    {
        var store = new AsyncXmlStore<CharFilterRow>();
        store.SetSettings(_dirs.NewSettings());
        return store;
    }

    public void Dispose() => _dirs.Dispose();
}
