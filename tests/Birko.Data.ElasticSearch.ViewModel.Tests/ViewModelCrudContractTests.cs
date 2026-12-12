using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
using Birko.Data.ElasticSearch.Repositories;
using Birko.Data.ElasticSearch.Stores;
using Birko.Data.Repositories;
using Birko.Tests.Shared.StoreContract;
using Xunit.Abstractions;

namespace Birko.Data.ElasticSearch.ViewModel.Tests;

/// <summary>
/// TASK-032's ViewModel round-trip contract (<c>tests/Shared/StoreContract</c>) through AsyncElasticSearchRepository,
/// live. Gated on <c>BIRKO_ES_URL</c>; each repository gets its own index prefix, deleted after.
/// </summary>
public sealed class ElasticViewModelCrudContractTests : ViewModelCrudContract, IDisposable
{
    private sealed class Repo : AsyncElasticSearchRepository<ViewModelCrudView, ViewModelCrudRow>
    {
        public Repo(AsyncElasticSearchStore<ViewModelCrudRow> store) : base(store) { }
        protected override void MapToModel(ViewModelCrudView source, ViewModelCrudRow target) => Map(source, target);
    }

    private static readonly HttpClient Http = new();
    private static string? Url => Environment.GetEnvironmentVariable("BIRKO_ES_URL");
    private readonly ITestOutputHelper _output;
    private readonly List<string> _prefixes = new();

    public ElasticViewModelCrudContractTests(ITestOutputHelper output) => _output = output;

    protected override bool Ready()
    {
        if (!string.IsNullOrWhiteSpace(Url)) return true;
        const string message = "SKIPPED: no live Elasticsearch. Set BIRKO_ES_URL (e.g. http://localhost:9200); "
                             + "set BIRKO_REQUIRE_LIVE to make its absence a failure.";
        _output.WriteLine(message);
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE")))
            throw new InvalidOperationException(message);
        return false;
    }

    protected override AbstractAsyncBulkViewModelRepository<ViewModelCrudView, ViewModelCrudRow> NewRepository()
    {
        var prefix = "birko032" + Guid.NewGuid().ToString("N");
        _prefixes.Add(prefix);
        var store = new AsyncElasticSearchStore<ViewModelCrudRow>();
        store.SetSettings(new Settings { Location = Url!, Name = prefix });
        return new Repo(store);
    }

    /// <summary>Elasticsearch is near-real-time: a write is searchable only after a refresh.</summary>
    protected override async Task Settle()
        => (await Http.PostAsync(Url!.TrimEnd('/') + "/_refresh", null)).EnsureSuccessStatusCode();

    public void Dispose()
    {
        foreach (var prefix in _prefixes)
        {
            try { Http.DeleteAsync(Url!.TrimEnd('/') + "/" + prefix + "*").GetAwaiter().GetResult(); } catch { }
        }
    }
}
