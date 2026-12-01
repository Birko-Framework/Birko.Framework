using System;
using System.Threading.Tasks;
using Birko.Data.MongoDB.Stores;
using Birko.Tests.Shared.Workflow;
using Birko.Workflow.Core;
using Birko.Workflow.MongoDB.Models;
using Xunit.Abstractions;

namespace Birko.Workflow.MongoDB.Tests;

/// <summary>
/// TASK-446 — the shared <see cref="WorkflowInstanceStoreContract"/> on a live MongoDB. Gated on <c>BIRKO_MONGO_HOST</c>
/// (<c>BIRKO_MONGO_PORT</c>, default 27017); skipped without it, failed under <c>BIRKO_REQUIRE_LIVE</c>. A database of its
/// own per fact, its collection dropped after. One store (one client) per fact serves every instance store and raw read.
/// </summary>
public sealed class MongoWorkflowInstanceStoreContractTests : WorkflowInstanceStoreContract
{
    private static string? Host => Environment.GetEnvironmentVariable("BIRKO_MONGO_HOST");
    private readonly Lazy<AsyncMongoDBStore<MongoWorkflowInstanceModel>> _store;

    public MongoWorkflowInstanceStoreContractTests(ITestOutputHelper output) : base(output)
    {
        var database = "birko_wf_" + Guid.NewGuid().ToString("N");
        _store = new(() =>
        {
            var settings = new Settings(Host!, database)
            {
                Port = int.TryParse(Environment.GetEnvironmentVariable("BIRKO_MONGO_PORT"), out var p) ? p : 27017,
            };
            var store = new AsyncMongoDBStore<MongoWorkflowInstanceModel>();
            store.SetSettings(settings);
            return store;
        });
    }

    protected override bool Ready() => LiveGate("BIRKO_MONGO_HOST");

    public override async Task DisposeAsync()
    {
        if (!_store.IsValueCreated) return;
        await _store.Value.DestroyAsync();
    }

    protected override IWorkflowInstanceStore<T> StoreFor<T>() => new MongoDBWorkflowInstanceStore<T>(_store.Value);

    protected override async Task<RawRow?> RawRowAsync(Guid id)
    {
        var m = await _store.Value.ReadFirstAsync(x => x.Guid == id);
        return m == null ? null : new RawRow(m.WorkflowName, m.CurrentState, m.Status, m.DataJson);
    }
}
