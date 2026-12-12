using System;
using System.Collections.Generic;
using Birko.Data.MongoDB.Repositories;
using Birko.Data.MongoDB.Stores;
using Birko.Data.Repositories;
using Birko.Tests.Shared.StoreContract;
using MongoDB.Driver;
using Xunit.Abstractions;

namespace Birko.Data.MongoDB.ViewModel.Tests;

/// <summary>
/// TASK-032's ViewModel round-trip contract (<c>tests/Shared/StoreContract</c>) through AsyncMongoDBRepository, live.
/// Gated on <c>BIRKO_MONGO_HOST</c>; each repository gets its own database, dropped after.
/// </summary>
public sealed class MongoViewModelCrudContractTests : ViewModelCrudContract, IDisposable
{
    private sealed class Repo : AsyncMongoDBRepository<ViewModelCrudView, ViewModelCrudRow>
    {
        public Repo(AsyncMongoDBStore<ViewModelCrudRow> store) : base(store) { }
        protected override void MapToModel(ViewModelCrudView source, ViewModelCrudRow target) => Map(source, target);
    }

    private const string HostEnv = "BIRKO_MONGO_HOST";
    private readonly ITestOutputHelper _output;
    private readonly List<string> _databases = new();
    private string? _host;

    public MongoViewModelCrudContractTests(ITestOutputHelper output) => _output = output;

    protected override bool Ready()
    {
        _host = Environment.GetEnvironmentVariable(HostEnv);
        if (!string.IsNullOrWhiteSpace(_host)) return true;
        const string message = "SKIPPED: no live MongoDB. Set " + HostEnv + " to exercise this test; "
                             + "set BIRKO_REQUIRE_LIVE to make its absence a failure.";
        _output.WriteLine(message);
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE")))
            throw new InvalidOperationException(message);
        return false;
    }

    protected override AbstractAsyncBulkViewModelRepository<ViewModelCrudView, ViewModelCrudRow> NewRepository()
    {
        var name = "birko_task032_" + Guid.NewGuid().ToString("N");
        _databases.Add(name);
        var store = new AsyncMongoDBStore<ViewModelCrudRow>();
        store.SetSettings(new Settings(_host!, name));
        return new Repo(store);
    }

    public void Dispose()
    {
        if (string.IsNullOrWhiteSpace(_host) || _databases.Count == 0) return;
        try
        {
            var client = new MongoClient($"mongodb://{_host}:27017");
            foreach (var db in _databases) client.DropDatabase(db);
        }
        catch { /* cleanup is best-effort */ }
    }
}
