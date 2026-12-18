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
/// <see cref="SaveAsync"/> saves an instance only while the stored one still has the version this copy was loaded or last
/// saved with (<see cref="WorkflowInstance{TData}.Version"/>), and bumps it (TASK-1093, the user's decision). A copy loaded
/// before someone else's save is refused with <see cref="WorkflowConcurrencyException"/> and writes nothing. Where the
/// backend's store is an <see cref="IAsyncConditionalUpdateStore{T}"/> (SQL, MongoDB, RavenDB, Cosmos DB, Elasticsearch,
/// InMemory) the check and the write are one compare-and-set; on the JSON and XML stores they run under a per-instance
/// lock, atomic for one store object in this process only (a second factory over the same folder keeps its own cache).
/// Two concurrent first saves of one new instance both try to create; the key refuses the second, reported as the same
/// <see cref="WorkflowConcurrencyException"/>.
/// </para>
/// <para>
/// The version on the instance is recorded when the write returns. Inside a transaction or unit of work that then rolls
/// back, the whole copy — its state, data, history and version — is ahead of what is stored: reload it before firing or
/// saving again (a save of the rolled-back copy is refused, never applied). A row written before the version existed reads
/// as version 0, like a new instance, so if it is deleted between its load and its first save, that save recreates it.
/// </para>
/// <para>
/// Inside a unit of work whose writes happen only at commit, a save of a stored instance is decided now and enforced at
/// the commit (TASK-1096): in a Cosmos DB transactional batch by the item's ETag (any write in between fails the batch);
/// in a RavenDB cluster-wide unit of work by its atomic guard — another cluster-wide write in between fails the commit,
/// but a plain write in between is overwritten (measured; the user's "guarded partly"). A conflict surfaces at the
/// commit, as that unit of work's own exception, not as <see cref="WorkflowConcurrencyException"/>. SQL transactions and
/// MongoDB sessions decide in the statement. (Elasticsearch's unit of work is a bulk buffer the store does not join.)
/// On RavenDB that means a save inside a unit of work can overwrite this store's own save of the instance made outside one
/// in between (it is a plain write) — the accepted limit. One save of an instance per unit of work: a second is refused
/// (the unit of work already writes it). The instance's version moves when the save returns, so after a failed or
/// rolled-back commit it is reloaded, as after any rolled-back transaction.
/// </para>
/// <para>
/// A table created before the <c>Version</c> column needs it added: schema-ensure never alters an existing table, so the
/// host runs <c>EnsureColumns</c> or a migration. The column is nullable; a row with no version (a column added later, a
/// MongoDB document written before the field) reads as version 0.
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
    private readonly IAsyncConditionalUpdateStore<WorkflowInstanceModel>? _claims;
    private readonly ISerializer? _serializer;


    /// <param name="factory">The backend's store factory.</param>
    /// <param name="serializer">The payload and history serializer; camelCase System.Text.Json when null.</param>
    public FactoryWorkflowInstanceStore(IStoreFactory factory, ISerializer? serializer = null)
    {
        ArgumentNullException.ThrowIfNull(factory);
        _store = factory.GetAsyncStore<WorkflowInstanceModel>();
        _claims = _store as IAsyncConditionalUpdateStore<WorkflowInstanceModel>;
        _serializer = serializer;
    }

    /// <summary>The factory's store underneath, for schema work and inspection.</summary>
    public IAsyncBulkStore<WorkflowInstanceModel> Store => _store;

    /// <summary>Creates the table, collection or index if it is missing (the deleted packages' <c>EnsureCreatedAsync</c>).</summary>
    public Task InitAsync(CancellationToken cancellationToken = default) => _store.InitAsync(cancellationToken);

    /// <summary>Drops the table, collection or index with every workflow's rows (the deleted packages' <c>DropAsync</c>).</summary>
    public Task DestroyAsync(CancellationToken cancellationToken = default) => _store.DestroyAsync(cancellationToken);

    /// <exception cref="WorkflowConcurrencyException">
    /// The stored instance was saved or deleted after this copy was loaded; nothing was written.
    /// </exception>
    public async Task<Guid> SaveAsync(string workflowName, WorkflowInstance<TData> instance, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(instance);
        return await UnderStripeAsync(instance.InstanceGuid, () => SaveCoreAsync(workflowName, instance, cancellationToken), cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Runs <paramref name="work"/> holding the instance's stripe on a store with no compare-and-set (JSON, XML); a save
    /// and a delete of one instance take turns there (TASK-1093's merge gate). A compare-and-set store needs no lock.
    /// </summary>
    private async Task<T> UnderStripeAsync<T>(Guid id, Func<Task<T>> work, CancellationToken cancellationToken)
    {
        if (_claims != null) return await work().ConfigureAwait(false);
        var stripe = WorkflowSaveStripes.For(id);
        await stripe.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await work().ConfigureAwait(false);
        }
        finally
        {
            stripe.Release();
        }
    }

    private async Task<Guid> SaveCoreAsync(string workflowName, WorkflowInstance<TData> instance, CancellationToken cancellationToken)
    {
        var id = instance.InstanceGuid;
        var expected = instance.Version;

        if (_claims != null)
        {
            // An instance never saved is created when no row has its id — a plain create, which a RavenDB or Cosmos DB unit
            // of work accepts where it refuses the compare-and-set (TASK-1093's merge gate).
            if (expected == 0 && await ReadByIdAsync(id, cancellationToken).ConfigureAwait(false) == null)
                return await CreateAsync(workflowName, instance, expected, cancellationToken).ConfigureAwait(false);

            // Over a stored row the conditional write decides, by the id (on Elasticsearch a search can lag the write, so a
            // pre-read by query could call a live row deleted). A read by id only explains a refusal.
            var next = expected + 1;
            // TASK-1096: inside a unit of work that writes at commit, the versioned save is decided now and enforced there.
            using var deferred = Birko.Data.Stores.DeferredDecision.Allow();
            var written = await _claims.UpdateIfAsync(
                id,
                StoredAt(expected, workflowName),
                m =>
                {
                    m.UpdateFromInstance(instance, _serializer);
                    m.Version = next;
                },
                cancellationToken).ConfigureAwait(false);
            if (written != null)
            {
                instance.SetStoredVersion(next);
                await MakeVisibleAsync(cancellationToken).ConfigureAwait(false);
                return id;
            }

            var stored = await ReadByIdAsync(id, cancellationToken).ConfigureAwait(false);
            if (stored != null)
            {
                WorkflowInstanceOwnership.RequireSameWorkflow(stored.WorkflowName, workflowName, id);
                throw new WorkflowConcurrencyException(workflowName, id, expected, stored.Version ?? 0);
            }
            return await CreateAsync(workflowName, instance, expected, cancellationToken).ConfigureAwait(false);
        }

        var existing = await ReadByIdAsync(id, cancellationToken).ConfigureAwait(false);
        if (existing == null) return await CreateAsync(workflowName, instance, expected, cancellationToken).ConfigureAwait(false);

        WorkflowInstanceOwnership.RequireSameWorkflow(existing.WorkflowName, workflowName, id);
        if ((existing.Version ?? 0) != expected)
            throw new WorkflowConcurrencyException(workflowName, id, expected, existing.Version ?? 0);
        // A fresh model, never the read one: a file store hands back its cached object, which must not change before the
        // write does (TASK-1093's merge gate; the store's own cache-before-write is TASK-1097).
        var updated = WorkflowInstanceModel.FromInstance(workflowName, instance, _serializer);
        updated.CreatedAt = existing.CreatedAt;
        updated.Version = expected + 1;
        await _store.UpdateAsync(updated, ct: cancellationToken).ConfigureAwait(false);
        instance.SetStoredVersion(expected + 1);
        await MakeVisibleAsync(cancellationToken).ConfigureAwait(false);
        return id;
    }

    /// <summary>
    /// The stored row a save at <paramref name="expected"/> may replace. Version 0 also matches a row with no version — one
    /// written before the field existed: a SQL column added later reads null, and a MongoDB document lacks the field,
    /// which a server-side <c>Version == 0</c> would never match (TASK-1093's merge gate).
    /// </summary>
    private static System.Linq.Expressions.Expression<Func<WorkflowInstanceModel, bool>> StoredAt(long expected, string workflowName)
        => expected == 0
            ? m => (m.Version == null || m.Version == 0) && m.WorkflowName == workflowName
            : m => m.Version == expected && m.WorkflowName == workflowName;

    private async Task<Guid> CreateAsync(string workflowName, WorkflowInstance<TData> instance, long expected, CancellationToken cancellationToken)
    {
        var id = instance.InstanceGuid;
        // A copy that was saved (version > 0) whose row is gone was deleted after it was loaded: saving would undo the delete.
        if (expected > 0)
            throw new WorkflowConcurrencyException(workflowName, id, expected, null);

        Guid created;
        try
        {
            created = await _store.CreateAsync(WorkflowInstanceModel.FromInstance(workflowName, instance, _serializer), ct: cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Birko.Data.Exceptions.StoreUniqueViolationException duplicate)
        {
            // Two first saves of one new instance raced and the other created it: the same conflict as a stale save, so a
            // host sees one exception type for it (TASK-1093's merge gate). A row of another workflow is that refusal instead.
            // The read only names the stored version; it can fail where the refusal aborted the caller's transaction
            // (PostgreSQL, TASK-685), and the conflict is the answer either way — its version then unknown.
            WorkflowInstanceModel? stored;
            try
            {
                stored = await ReadByIdAsync(id, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception readFailure) when (readFailure is not OperationCanceledException)
            {
                throw new WorkflowConcurrencyException(workflowName, id, expected, null, duplicate);
            }
            if (stored != null) WorkflowInstanceOwnership.RequireSameWorkflow(stored.WorkflowName, workflowName, id);
            throw new WorkflowConcurrencyException(workflowName, id, expected, stored?.Version, duplicate);
        }
        // SH-M421: a store that wrote nothing (one with no connection answers Guid.Empty) is not a saved instance.
        if (created == Guid.Empty)
        {
            throw new InvalidOperationException(
                $"Saving workflow instance {id} wrote nothing: the store returned no id. Is the store configured?");
        }
        // Recorded as soon as the write lands, so a refresh that fails after it cannot leave the copy one version behind.
        instance.SetStoredVersion(1);
        await MakeVisibleAsync(cancellationToken).ConfigureAwait(false);
        return created;
    }

    /// <summary>
    /// The row by its id — a get, not a search, so on Elasticsearch it sees a write a search may not yet (TASK-1093's merge
    /// gate): the save decides on what is stored, never on what an index has caught up with.
    /// </summary>
    private Task<WorkflowInstanceModel?> ReadByIdAsync(Guid id, CancellationToken ct)
        => ((IAsyncStore<WorkflowInstanceModel>)_store).ReadAsync(id, ct);

    public async Task<WorkflowInstance<TData>?> LoadAsync(Guid instanceId, CancellationToken cancellationToken = default)
    {
        var model = await _store.ReadFirstAsync(m => m.Guid == instanceId, cancellationToken).ConfigureAwait(false);
        return model?.ToInstance<TData>(_serializer);
    }

    public Task DeleteAsync(Guid instanceId, CancellationToken cancellationToken = default)
        => UnderStripeAsync(instanceId, async () =>
        {
            var model = await _store.ReadFirstAsync(m => m.Guid == instanceId, cancellationToken).ConfigureAwait(false);
            if (model == null) return true;
            await _store.DeleteAsync(model, cancellationToken).ConfigureAwait(false);
            await MakeVisibleAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }, cancellationToken);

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

/// <summary>
/// Serializes a save and a delete of one instance on a store with no compare-and-set (JSON, XML), across every
/// <see cref="FactoryWorkflowInstanceStore{TData}"/> in the process whatever its <c>TData</c> — non-generic, so one array
/// (TASK-1093's merge gate: a static on the generic class was one array per <c>TData</c>). Striped by instance id: bounded,
/// and two instances sharing a stripe only wait for each other.
/// </summary>
internal static class WorkflowSaveStripes
{
    private static readonly SemaphoreSlim[] Stripes = Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1, 1)).ToArray();

    public static SemaphoreSlim For(Guid id) => Stripes[(id.GetHashCode() & int.MaxValue) % Stripes.Length];
}
