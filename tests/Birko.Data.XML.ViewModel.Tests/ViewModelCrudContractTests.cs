using System;
using System.Collections.Generic;
using System.IO;
using Birko.Configuration;
using Birko.Data.Repositories;
using Birko.Data.XML.Repositories;
using Birko.Data.XML.Stores;
using Birko.Tests.Shared.StoreContract;

namespace Birko.Data.XML.ViewModel.Tests;

/// <summary>TASK-032's ViewModel round-trip contract (<c>tests/Shared/StoreContract</c>) through AsyncXmlRepository.</summary>
public sealed class XmlViewModelCrudContractTests : ViewModelCrudContract, IDisposable
{
    private sealed class Repo : AsyncXmlRepository<ViewModelCrudView, ViewModelCrudRow>
    {
        public Repo(AsyncXmlStore<ViewModelCrudRow> store) : base(store) { }
        protected override void MapToModel(ViewModelCrudView source, ViewModelCrudRow target) => Map(source, target);
    }

    private readonly List<string> _dirs = new();

    protected override AbstractAsyncBulkViewModelRepository<ViewModelCrudView, ViewModelCrudRow> NewRepository()
    {
        var dir = Path.Combine(Path.GetTempPath(), "birko-xml-vm-032-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        _dirs.Add(dir);
        var store = new AsyncXmlStore<ViewModelCrudRow>();
        store.SetSettings(new Settings(dir, "rows.xml"));
        return new Repo(store);
    }

    public void Dispose()
    {
        foreach (var d in _dirs) TestTempDirectory.Delete(d);
    }
}
