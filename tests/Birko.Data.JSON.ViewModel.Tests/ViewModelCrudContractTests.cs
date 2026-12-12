using System;
using System.Collections.Generic;
using System.IO;
using Birko.Configuration;
using Birko.Data.JSON.Repositories;
using Birko.Data.JSON.Stores;
using Birko.Data.Repositories;
using Birko.Tests.Shared.StoreContract;

namespace Birko.Data.JSON.ViewModel.Tests;

/// <summary>TASK-032's ViewModel round-trip contract (<c>tests/Shared/StoreContract</c>) through AsyncJsonRepository.</summary>
public sealed class JsonViewModelCrudContractTests : ViewModelCrudContract, IDisposable
{
    private sealed class Repo : AsyncJsonRepository<ViewModelCrudView, ViewModelCrudRow>
    {
        public Repo(AsyncJsonStore<ViewModelCrudRow> store) : base(store) { }
        protected override void MapToModel(ViewModelCrudView source, ViewModelCrudRow target) => Map(source, target);
    }

    private readonly List<string> _dirs = new();

    protected override AbstractAsyncBulkViewModelRepository<ViewModelCrudView, ViewModelCrudRow> NewRepository()
    {
        var dir = Path.Combine(Path.GetTempPath(), "birko-json-vm-032-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        _dirs.Add(dir);
        var store = new AsyncJsonStore<ViewModelCrudRow>();
        store.SetSettings(new Settings(dir, "rows.json"));
        return new Repo(store);
    }

    public void Dispose()
    {
        foreach (var d in _dirs) TestTempDirectory.Delete(d);
    }
}
