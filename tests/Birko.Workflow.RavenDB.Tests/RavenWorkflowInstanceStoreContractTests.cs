using System;
using System.Threading.Tasks;
using Birko.Data.RavenDB.Stores;
using Birko.Tests.Shared.Workflow;
using Birko.Workflow.Core;
using Birko.Workflow.RavenDB.Models;
using Xunit.Abstractions;

namespace Birko.Workflow.RavenDB.Tests;

/// <summary>
/// TASK-446 — the shared <see cref="WorkflowInstanceStoreContract"/> on a live RavenDB. Gated on <c>BIRKO_RAVEN_URL</c>;
/// skipped without it, failed under <c>BIRKO_REQUIRE_LIVE</c>. A database of its own per fact, deleted after; one store
/// (one document store) per fact serves every instance store and raw read. The store waits for its indexes after every
/// save (TASK-828), so no settle step is needed here.
/// </summary>
public sealed class RavenWorkflowInstanceStoreContractTests : WorkflowInstanceStoreContract
{
    private readonly Lazy<AsyncRavenDBStore<RavenWorkflowInstanceModel>> _store;

    public RavenWorkflowInstanceStoreContractTests(ITestOutputHelper output) : base(output)
    {
        var database = "birko_wf_" + Guid.NewGuid().ToString("N");
        _store = new(() =>
        {
            var store = new AsyncRavenDBStore<RavenWorkflowInstanceModel>();
            store.SetSettings(new Settings(Environment.GetEnvironmentVariable("BIRKO_RAVEN_URL")!, database));
            return store;
        });
    }

    protected override bool Ready() => LiveGate("BIRKO_RAVEN_URL");

    public override async Task DisposeAsync()
    {
        if (!_store.IsValueCreated) return;
        await _store.Value.DestroyAsync();
    }

    protected override IWorkflowInstanceStore<T> StoreFor<T>() => new RavenDBWorkflowInstanceStore<T>(_store.Value);

    protected override async Task<RawRow?> RawRowAsync(Guid id)
    {
        var m = await _store.Value.ReadFirstAsync(x => x.Guid == id);
        return m == null ? null : new RawRow(m.WorkflowName, m.CurrentState, m.Status, m.DataJson);
    }
}
