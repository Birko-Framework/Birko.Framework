using System;
using Birko.Data.Stores;
using Birko.Data.XML.Stores;
using Birko.Tests.Shared.StoreContract;

namespace Birko.Data.XML.Tests;

/// <summary>TASK-1054's exact string equality contract (<c>tests/Shared/StoreContract</c>) on the XML store.</summary>
public sealed class XmlStringExactContractTests : StringExactContract, IDisposable
{
    private readonly TempDirs _dirs = new();

    protected override IAsyncBulkStore<StringExactRow> NewStore()
    {
        var store = new AsyncXmlStore<StringExactRow>();
        store.SetSettings(_dirs.NewSettings());
        return store;
    }

    public void Dispose() => _dirs.Dispose();
}
