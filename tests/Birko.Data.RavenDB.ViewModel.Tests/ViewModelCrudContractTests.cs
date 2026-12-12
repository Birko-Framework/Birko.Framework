using System;
using System.Collections.Generic;
using Birko.Data.RavenDB.Repositories;
using Birko.Data.RavenDB.Stores;
using Birko.Data.Repositories;
using Birko.Tests.Shared.StoreContract;
using Raven.Client.Documents;
using Raven.Client.ServerWide.Operations;
using Xunit.Abstractions;

namespace Birko.Data.RavenDB.ViewModel.Tests;

/// <summary>
/// TASK-032's ViewModel round-trip contract (<c>tests/Shared/StoreContract</c>) through AsyncRavenDBRepository, live.
/// Gated on <c>BIRKO_RAVEN_URL</c>; each repository gets its own database, deleted after.
/// </summary>
public sealed class RavenViewModelCrudContractTests : ViewModelCrudContract, IDisposable
{
    private sealed class Repo : AsyncRavenDBRepository<ViewModelCrudView, ViewModelCrudRow>
    {
        public Repo(AsyncRavenDBStore<ViewModelCrudRow> store) : base(store) { }
        protected override void MapToModel(ViewModelCrudView source, ViewModelCrudRow target) => Map(source, target);
    }

    private static string? Url => Environment.GetEnvironmentVariable("BIRKO_RAVEN_URL");
    private readonly ITestOutputHelper _output;
    private readonly List<string> _databases = new();
    private readonly List<IDisposable> _stores = new();

    public RavenViewModelCrudContractTests(ITestOutputHelper output) => _output = output;

    protected override bool Ready()
    {
        if (!string.IsNullOrWhiteSpace(Url)) return true;
        const string message = "SKIPPED: no live RavenDB. Set BIRKO_RAVEN_URL (e.g. http://localhost:8080); "
                             + "set BIRKO_REQUIRE_LIVE to make its absence a failure.";
        _output.WriteLine(message);
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE")))
            throw new InvalidOperationException(message);
        return false;
    }

    protected override AbstractAsyncBulkViewModelRepository<ViewModelCrudView, ViewModelCrudRow> NewRepository()
    {
        var db = "birko-task032-" + Guid.NewGuid().ToString("N");
        _databases.Add(db);
        var store = new AsyncRavenDBStore<ViewModelCrudRow>(Url!, db);
        _stores.Add(store);
        return new Repo(store);
    }

    public void Dispose()
    {
        foreach (var s in _stores) { try { s.Dispose(); } catch { } }
        if (string.IsNullOrWhiteSpace(Url) || _databases.Count == 0) return;
        try
        {
            using var admin = new DocumentStore { Urls = new[] { Url! } }.Initialize();
            foreach (var db in _databases)
                admin.Maintenance.Server.Send(new DeleteDatabasesOperation(db, hardDelete: true));
        }
        catch { /* cleanup is best-effort */ }
    }
}
