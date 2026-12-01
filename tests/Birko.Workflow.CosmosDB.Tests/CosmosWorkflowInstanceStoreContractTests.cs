using System;
using System.Net;
using System.Threading.Tasks;
using Birko.Data.CosmosDB.Stores;
using Birko.Tests.Shared.Workflow;
using Birko.Workflow.Core;
using Birko.Workflow.CosmosDB.Models;
using Microsoft.Azure.Cosmos;
using Xunit.Abstractions;

namespace Birko.Workflow.CosmosDB.Tests;

/// <summary>
/// TASK-446 — the shared <see cref="WorkflowInstanceStoreContract"/> on a live Cosmos DB (the emulator in CI). Gated on
/// <c>BIRKO_COSMOS_CONNECTION</c> (+ <c>BIRKO_COSMOS_CONNECTION_MODE=Gateway</c> for the emulator); skipped without it,
/// failed under <c>BIRKO_REQUIRE_LIVE</c>. A database of its own per fact, deleted after; one store (one client) per fact
/// serves every instance store and raw read.
/// </summary>
public sealed class CosmosWorkflowInstanceStoreContractTests : WorkflowInstanceStoreContract
{
    private readonly Lazy<AsyncCosmosDBStore<CosmosWorkflowInstanceModel>> _store;

    public CosmosWorkflowInstanceStoreContractTests(ITestOutputHelper output) : base(output)
    {
        var database = "birko_wf_" + Guid.NewGuid().ToString("N");
        _store = new(() =>
        {
            var settings = new Settings();
            if (string.Equals(Environment.GetEnvironmentVariable("BIRKO_COSMOS_CONNECTION_MODE"), "Gateway", StringComparison.OrdinalIgnoreCase))
                settings.ConnectionMode = ConnectionMode.Gateway;
            return new AsyncCosmosDBStore<CosmosWorkflowInstanceModel>(
                Environment.GetEnvironmentVariable("BIRKO_COSMOS_CONNECTION")!, database, null, settings);
        });
    }

    protected override bool Ready() => LiveGate("BIRKO_COSMOS_CONNECTION");

    /// <summary>Deletes the fact's database only if the store reached it; it never creates one in order to delete it.</summary>
    public override async Task DisposeAsync()
    {
        if (!_store.IsValueCreated || _store.Value.Container is not { } container) return;
        try { await container.Database.DeleteAsync(); }
        catch (CosmosException e) when (e.StatusCode == HttpStatusCode.NotFound) { }
    }

    protected override IWorkflowInstanceStore<T> StoreFor<T>() => new CosmosDBWorkflowInstanceStore<T>(_store.Value);

    protected override async Task<RawRow?> RawRowAsync(Guid id)
    {
        var m = await _store.Value.ReadFirstAsync(x => x.Guid == id);
        return m == null ? null : new RawRow(m.WorkflowName, m.CurrentState, m.Status, m.DataJson);
    }
}
