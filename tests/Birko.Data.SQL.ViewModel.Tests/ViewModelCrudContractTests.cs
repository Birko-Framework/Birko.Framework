using System;
using System.IO;
using Birko.Data.Repositories;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.Repositories;
using Birko.Data.SQL.SqLite.Stores;
using Birko.Tests.Shared.StoreContract;

namespace Birko.Data.SQL.ViewModel.Tests;

/// <summary>TASK-032's ViewModel round-trip contract (<c>tests/Shared/StoreContract</c>) through AsyncDataBaseRepository on SQLite.</summary>
public sealed class SQLiteViewModelCrudContractTests : ViewModelCrudContract, IDisposable
{
    // The shared row carries no SQL attribute, so the provider is told its table.
    static SQLiteViewModelCrudContractTests() => Birko.Data.SQL.DataBase.RegisterTableName(typeof(ViewModelCrudRow), TableName);

    private sealed class Repo : AsyncDataBaseRepository<SqLiteConnector, ViewModelCrudView, ViewModelCrudRow>
    {
        public Repo(AsyncSQLiteStore<ViewModelCrudRow> store) : base(store) { }
        protected override void MapToModel(ViewModelCrudView source, ViewModelCrudRow target) => Map(source, target);
    }

    private readonly string _root = Path.Combine(Path.GetTempPath(), "birko-sqlite-vm-032-" + Guid.NewGuid().ToString("N"));

    public SQLiteViewModelCrudContractTests() => Directory.CreateDirectory(_root);

    protected override AbstractAsyncBulkViewModelRepository<ViewModelCrudView, ViewModelCrudRow> NewRepository()
    {
        var store = new AsyncSQLiteStore<ViewModelCrudRow>();
        store.SetSettings(new SqLiteSettings(_root, $"t032-{Guid.NewGuid():N}.db"));
        return new Repo(store);
    }

    public void Dispose() => TestTempDirectory.Delete(_root);
}
