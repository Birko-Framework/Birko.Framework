using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Birko.Data.Stores;
using Birko.Serialization;
using Birko.Workflow.Core;
using Birko.Workflow.Execution;
using Birko.Workflow.Stores.Models;

namespace Birko.Workflow.Stores;

/// <summary>
/// Workflow instance persistence over any backend's <see cref="IStoreFactory"/> (TASK-1032, the user's decision): SQL
/// (SQLite, PostgreSQL, MySQL, SQL Server), MongoDB, RavenDB, Cosmos DB, Elasticsearch, JSON, XML and InMemory alike.
/// It replaced the seven per-backend <c>Birko.Workflow.&lt;backend&gt;</c> packages, which were the same logic over seven
/// store types and had drifted apart.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="SaveAsync"/> is a read-then-write upsert: callers MUST serialize saves per instance id (CR-M274). Two
/// concurrent saves of one new instance can both read nothing and both create, and the second insert is refused by the key.
/// </para>
/// <para>
/// Every row of every workflow shares one table or collection, so a save onto an id that belongs to another workflow is
/// refused (<see cref="WorkflowInstanceOwnershipException"/>, SH-H057), and every lookup filters by workflow name (SH-H056).
/// On a store whose searches see a write only after a refresh (<see cref="IAsyncRefreshableStore"/>: Elasticsearch), each
/// write is refreshed, so a lookup right after a save finds it.
/// </para>
/// </remarks>
public class FactoryWorkflowInstanceStore<TData> : IWorkflowInstanceStore<TData> where TData : class
{
    private readonly IAsyncBulkStore<WorkflowInstanceModel> _store;
    private readonly ISerializer? _serializer;

    /// <param name="factory">The backend's store factory.</param>
    /// <param name="serializer">The payload and history serializer; camelCase System.Text.Json when null.</param>
    public FactoryWorkflowInstanceStore(IStoreFactory factory, ISerializer? serializer = null)
    {
        ArgumentNullException.ThrowIfNull(factory);
        _store = factory.GetAsyncStore<WorkflowInstanceModel>();
        _serializer = serializer;
    }

    /// <summary>The factory's store underneath, for schema work and inspection.</summary>
    public IAsyncBulkStore<WorkflowInstanceModel> Store => _store;

    /// <summary>Creates the table, collection or index if it is missing (the deleted packages' <c>EnsureCreatedAsync</c>).</summary>
    public Task InitAsync(CancellationToken cancellationToken = default) => _store.InitAsync(cancellationToken);

    /// <summary>Drops the table, collection or index with every workflow's rows (the deleted packages' <c>DropAsync</c>).</summary>
    public Task DestroyAsync(CancellationToken cancellationToken = default) => _store.DestroyAsync(cancellationToken);

    public async Task<Guid> SaveAsync(string workflowName, WorkflowInstance<TData> instance, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(instance);
        var id = instance.InstanceGuid;
        var existing = await _store.ReadFirstAsync(m => m.Guid == id, cancellationToken).ConfigureAwait(false);
        if (existing != null)
        {
            WorkflowInstanceOwnership.RequireSameWorkflow(existing.WorkflowName, workflowName, id);
            existing.UpdateFromInstance(instance, _serializer);
            await _store.UpdateAsync(existing, ct: cancellationToken).ConfigureAwait(false);
            await MakeVisibleAsync(cancellationToken).ConfigureAwait(false);
            return id;
        }

        var created = await _store.CreateAsync(WorkflowInstanceModel.FromInstance(workflowName, instance, _serializer), ct: cancellationToken)
            .ConfigureAwait(false);
        // SH-M421: a store that wrote nothing (one with no connection answers Guid.Empty) is not a saved instance.
        if (created == Guid.Empty)
        {
            throw new InvalidOperationException(
                $"Saving workflow instance {id} wrote nothing: the store returned no id. Is the store configured?");
        }
        await MakeVisibleAsync(cancellationToken).ConfigureAwait(false);
        return created;
    }

    public async Task<WorkflowInstance<TData>?> LoadAsync(Guid instanceId, CancellationToken cancellationToken = default)
    {
        var model = await _store.ReadFirstAsync(m => m.Guid == instanceId, cancellationToken).ConfigureAwait(false);
        return model?.ToInstance<TData>(_serializer);
    }

    public async Task DeleteAsync(Guid instanceId, CancellationToken cancellationToken = default)
    {
        var model = await _store.ReadFirstAsync(m => m.Guid == instanceId, cancellationToken).ConfigureAwait(false);
        if (model == null) return;
        await _store.DeleteAsync(model, cancellationToken).ConfigureAwait(false);
        await MakeVisibleAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task<IEnumerable<WorkflowInstance<TData>>> FindByStateAsync(string workflowName, string state, int limit = 100, CancellationToken cancellationToken = default)
        => FindAsync(m => m.WorkflowName == workflowName && m.CurrentState == state, limit, cancellationToken);

    public Task<IEnumerable<WorkflowInstance<TData>>> FindByStatusAsync(string workflowName, WorkflowStatus status, int limit = 100, CancellationToken cancellationToken = default)
    {
        var statusInt = (int)status;
        return FindAsync(m => m.WorkflowName == workflowName && m.Status == statusInt, limit, cancellationToken);
    }

    public Task<IEnumerable<WorkflowInstance<TData>>> FindByWorkflowNameAsync(string workflowName, int limit = 100, CancellationToken cancellationToken = default)
        => FindAsync(m => m.WorkflowName == workflowName, limit, cancellationToken);

    private async Task<IEnumerable<WorkflowInstance<TData>>> FindAsync(
        System.Linq.Expressions.Expression<Func<WorkflowInstanceModel, bool>> filter, int limit, CancellationToken cancellationToken)
    {
        var models = await _store.ReadAsync(
            filter: filter,
            orderBy: OrderBy<WorkflowInstanceModel>.ByDescending(m => m.UpdatedAt),
            limit: limit,
            ct: cancellationToken).ConfigureAwait(false);
        return models.Select(m => m.ToInstance<TData>(_serializer)).ToList();
    }

    private Task MakeVisibleAsync(CancellationToken ct)
        => _store is IAsyncRefreshableStore refreshable ? refreshable.RefreshAsync(ct) : Task.CompletedTask;
}
