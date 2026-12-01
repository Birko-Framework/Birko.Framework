using System;
using System.Net.Http;
using System.Threading.Tasks;
using Birko.Data.ElasticSearch.Stores;
using Birko.Tests.Shared.Workflow;
using Birko.Workflow.Core;
using Birko.Workflow.ElasticSearch.Models;
using Xunit.Abstractions;

namespace Birko.Workflow.ElasticSearch.Tests;

/// <summary>
/// TASK-446 — the shared <see cref="WorkflowInstanceStoreContract"/> on a live Elasticsearch, beside TASK-613's
/// <see cref="ElasticSearchWorkflowInstanceStoreLiveTests"/> (which pins the keyword-field defect). Gated on
/// <c>BIRKO_ES_URL</c>; skipped without it, failed under <c>BIRKO_REQUIRE_LIVE</c>. An index prefix of its own per fact,
/// deleted after; every read is preceded by a refresh, since a search does not see a write until one.
/// </summary>
public sealed class ElasticSearchWorkflowInstanceStoreContractTests(ITestOutputHelper output) : WorkflowInstanceStoreContract(output)
{
    private static readonly HttpClient Http = new();
    private static string? Url => Environment.GetEnvironmentVariable("BIRKO_ES_URL");
    private readonly string _prefix = "birko446" + Guid.NewGuid().ToString("N");

    private Settings Settings() => new() { Location = Url!, Name = _prefix };

    private AsyncElasticSearchStore<ElasticWorkflowInstanceModel> RawStore()
    {
        var store = new AsyncElasticSearchStore<ElasticWorkflowInstanceModel>();
        store.SetSettings(Settings());
        return store;
    }

    protected override bool Ready() => LiveGate("BIRKO_ES_URL");

    protected override async Task SettleAsync() =>
        (await Http.PostAsync(Url!.TrimEnd('/') + "/" + _prefix + "*/_refresh", null)).EnsureSuccessStatusCode();

    /// <summary>
    /// Deletes this fact's indices by name: a wildcard DELETE is refused by default from Elasticsearch 8
    /// (<c>action.destructive_requires_name</c>), and the refusal would leave them behind unseen.
    /// </summary>
    public override async Task DisposeAsync()
    {
        if (string.IsNullOrWhiteSpace(Url)) return;
        var root = Url.TrimEnd('/');
        var names = await Http.GetStringAsync(root + "/_cat/indices/" + _prefix + "*?h=index");
        foreach (var name in names.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            (await Http.DeleteAsync(root + "/" + name)).EnsureSuccessStatusCode();
    }

    protected override IWorkflowInstanceStore<T> StoreFor<T>() => new ElasticSearchWorkflowInstanceStore<T>(Settings());

    protected override async Task<RawRow?> RawRowAsync(Guid id)
    {
        await SettleAsync();
        var m = await RawStore().ReadFirstAsync(x => x.Guid == id);
        return m == null ? null : new RawRow(m.WorkflowName, m.CurrentState, m.Status, m.DataJson);
    }
}
