using Birko.Data.SQL.Connectors;
using Birko.Data.Stores;
using Birko.Configuration;
using System;
using Birko.Data.Exceptions;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;

namespace Birko.Data.SQL.Stores
{
    /// <summary>
    /// Async bulk database store that provides optimized bulk operations.
    /// Extends <see cref="AsyncDataBaseStore{DB, T}"/> with async bulk CRUD capabilities.
    /// Uses Template Method pattern — concrete stores override *CoreAsync methods.
    /// </summary>
    /// <typeparam name="DB">The type of database connector, must inherit from <see cref="AbstractConnector"/>.</typeparam>
    /// <typeparam name="T">The type of entity, must inherit from <see cref="Models.AbstractModel"/>.</typeparam>
    public class AsyncDataBaseBulkStore<DB, T> : AsyncDataBaseStore<DB, T>, IAsyncBulkStore<T>, IAsyncAggregatableStore<T>, IAsyncSqlBulkStore<T>, ISqlLockingReadStore<T>
        where T : Models.AbstractModel
        where DB : AbstractConnector
    {
        /// <summary>
        /// Initializes a new instance of the AsyncDataBaseBulkStore class.
        /// </summary>
        public AsyncDataBaseBulkStore()
            : base()
        {
        }

        #region Bulk Read Operations

        /// <inheritdoc />
        public virtual async Task<IEnumerable<T>> ReadAsync(
            Expression<Func<T, bool>>? filter,
            OrderBy<T>? orderBy = null,
            int? limit = null,
            int? offset = null,
            CancellationToken ct = default)
        {
            await EnsureInitializedAsync(ct).ConfigureAwait(false);
            return await ReadCoreAsync(filter, orderBy, limit, offset, ct).ConfigureAwait(false);
        }

        /// <summary>
        /// Core bulk read implementation. Override in concrete stores for provider-specific behavior.
        /// </summary>
        protected virtual async Task<IEnumerable<T>> ReadCoreAsync(
            Expression<Func<T, bool>>? filter = null,
            OrderBy<T>? orderBy = null,
            int? limit = null,
            int? offset = null,
            CancellationToken ct = default)
        {
            if (Connector == null) return Enumerable.Empty<T>();
            using var _tx = EnterTransactionScope();

            if (AsyncConnector != null)
            {
                var items = new List<T>();
                await foreach (var item in AsyncConnector.SelectAsync(typeof(T), filter as LambdaExpression, orderBy?.ToDictionary(), limit, offset, ct))
                {
                    if (item is T typed) items.Add(typed);
                }
                return items;
            }

            // SH-M024 (TASK-170): Select is an iterator, so Task.Run only built it and the query ran later, on the caller's
            // thread, outside its try/catch. It is enumerated inside the task now.
            // SH-L032: Select is an iterator and never null, so no null branch.
            return await Task.Run(() => (IEnumerable<T>)Connector!.Select(typeof(T), filter as LambdaExpression, orderBy?.ToDictionary(), limit, offset).OfType<T>().ToList(), ct).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public virtual async Task<IEnumerable<T>> ReadAsync(CancellationToken ct = default)
        {
            return await ReadAsync(null, null, null, null, ct).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public virtual Task<T?> ReadFirstAsync(Expression<Func<T, bool>>? filter = null, CancellationToken ct = default)
        {
            // base = AsyncDataBaseStore<DB, T> — resolves to the single-result ReadAsync(filter, ct)
            // (LIMIT 1 via ReadCoreAsync) the bulk overload hides here.
            return base.ReadAsync(filter, ct);
        }

        #endregion

        #region Bulk Write Operations

        /// <summary>
        /// SH-M028 (TASK-629). Runs one async bulk collection write as ONE transaction. Each item used to commit on its own, so a
        /// failure (or a cancelled token) at item k left items 0..k-1 written and the caller unable to tell how far it
        /// got. Inside an existing boundary (an ambient transaction for this database, or the store's own transaction
        /// context) nothing changes: the write joins it, as every write does (TASK-240). Otherwise the batch opens its
        /// own transaction and publishes it as the ambient scope, so each per-item write and a provider's native bulk
        /// insert join it; it commits at the end and rolls back on any failure.
        /// </summary>
        /// <remarks>
        /// One exception commits: <see cref="EntityNotFoundException"/> from a collection update is TASK-555's report of
        /// the items that were not stored, raised AFTER every stored item was written, which is that contract. It is a
        /// zero-row UPDATE, not a database error, so the transaction is still usable.
        /// <para>
        /// The boundary itself is the connector's <c>RunAtomicallyAsync</c> (TASK-838, its one producer): the store's own
        /// transaction context is published as the ambient first, so the connector joins it.
        /// </para>
        /// </remarks>
        protected async Task AtomicallyAsync(Func<Task> write, CancellationToken ct)
        {
            using var joined = EnterTransactionScope();
            if (Connector == null)
            {
                await write().ConfigureAwait(false);
                return;
            }
            await Connector.RunAtomicallyAsync(async () =>
            {
                await write().ConfigureAwait(false);
                return true;
            }, ct, ex => ex is Exceptions.EntityNotFoundException).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public virtual async Task CreateAsync(
            IEnumerable<T> data,
            StoreDataDelegate<T>? storeDelegate = null,
            CancellationToken ct = default)
        {
            await EnsureInitializedAsync(ct).ConfigureAwait(false);
            try
            {
                await AtomicallyAsync(() => CreateCoreAsync(data, storeDelegate, ct), ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (DuplicateCreate.IsDuplicate(Connector, ex))
            {
                // TASK-567. Here, around the seam, so a provider's native bulk insert (COPY, multi-row INSERT) is covered
                // whether or not it overrides CreateCoreAsync (rule 12).
                throw DuplicateCreate.Refusal(typeof(T), ex);
            }
        }

        /// <summary>
        /// Core bulk create implementation. Override in concrete stores for provider-specific behavior.
        /// </summary>
        protected virtual async Task CreateCoreAsync(
            IEnumerable<T> data,
            StoreDataDelegate<T>? storeDelegate = null,
            CancellationToken ct = default)
        {
            foreach (var item in data.Where(x => x != null))   // TASK-714
            {
                await CreateAsync(item, storeDelegate, ct).ConfigureAwait(false);
            }
        }

        /// <inheritdoc />
        /// <remarks>TASK-1157: the statement is the ordinary read's with the provider's lock clause
        /// (<see cref="Connectors.AbstractConnector.SelectLockedAsync"/>).</remarks>
        public async Task<IReadOnlyList<T>> ReadLockedAsync(
            Expression<Func<T, bool>>? filter,
            OrderBy<T>? orderBy,
            int limit,
            Connectors.RowLockWait wait = Connectors.RowLockWait.Wait,
            CancellationToken ct = default)
        {
            await EnsureInitializedAsync(ct).ConfigureAwait(false);
            if (Connector == null) return Array.Empty<T>();
            using var _tx = EnterTransactionScope();
            var rows = await Connector.SelectLockedAsync(typeof(T), filter != null ? DataBase.ParseConditionExpression(filter) : null,
                orderBy?.ToDictionary(), limit, wait, ct).ConfigureAwait(false);
            return rows.OfType<T>().ToList();
        }

        /// <summary>
        /// TASK-1153 (asked by FinStat): creates the entities of an asynchronous stream without holding them all, through
        /// the provider's native bulk path in chunks (<see cref="Connectors.AbstractConnector.BulkInsertAsync(Type, IAsyncEnumerable{object}, CancellationToken)"/>).
        /// Each entity is prepared as it streams past, as the collection overload prepares it: a null is skipped, a null or
        /// empty <c>Guid</c> gets a new one, and <paramref name="storeDelegate"/> is applied. All of it is one transaction
        /// (the store's boundary, or the caller's unit of work): a failure part-way leaves nothing written. Not retried,
        /// since a stream is read once.
        /// </summary>
        public virtual async Task CreateAsync(
            IAsyncEnumerable<T> data,
            StoreDataDelegate<T>? storeDelegate = null,
            CancellationToken ct = default)
        {
            await EnsureInitializedAsync(ct).ConfigureAwait(false);
            try
            {
                await AtomicallyAsync(() => CreateCoreAsync(data, storeDelegate, ct), ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (DuplicateCreate.IsDuplicate(Connector, ex))
            {
                throw DuplicateCreate.Refusal(typeof(T), ex); // TASK-567, as the collection overload
            }
        }

        /// <summary>TASK-1153: the streamed bulk create's seam. The default streams through the connector's bulk insert.</summary>
        protected virtual async Task CreateCoreAsync(
            IAsyncEnumerable<T> data,
            StoreDataDelegate<T>? storeDelegate,
            CancellationToken ct)
        {
            if (Connector == null || data == null) return;
            using var _tx = EnterTransactionScope();
            await Connector.BulkInsertAsync(typeof(T), PreparedRows(data, storeDelegate, ct), ct).ConfigureAwait(false);
        }

        private static async IAsyncEnumerable<object> PreparedRows(
            IAsyncEnumerable<T> data,
            StoreDataDelegate<T>? storeDelegate,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
        {
            await foreach (var item in data.WithCancellation(ct).ConfigureAwait(false))
            {
                if (item == null) continue; // TASK-714, as the collection overload
                item.EnsureGuid();
                yield return StoreDelegates.Apply(storeDelegate, item);
            }
        }

        /// <inheritdoc />
        public virtual async Task UpdateAsync(
            IEnumerable<T> data,
            StoreDataDelegate<T>? storeDelegate = null,
            CancellationToken ct = default)
        {
            await EnsureInitializedAsync(ct).ConfigureAwait(false);
            try
            {
                await AtomicallyAsync(() => UpdateCoreAsync(data, storeDelegate, ct), ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not Birko.Data.Exceptions.StoreUniqueViolationException && IsDuplicateKeyException(ex))
            {
                // TASK-632: an update colliding with a unique index is recognisable on every provider, as a create is.
                throw Birko.Data.Exceptions.StoreException.UniqueViolation(typeof(T), ex);
            }
        }

        /// <summary>
        /// Core bulk update implementation. Override in concrete stores for provider-specific behavior.
        /// </summary>
        protected virtual async Task UpdateCoreAsync(
            IEnumerable<T> data,
            StoreDataDelegate<T>? storeDelegate = null,
            CancellationToken ct = default)
        {
            // TASK-555: each item's miss is collected rather than ending the batch — the stored ones are still written.
            var missing = new List<Guid>();
            foreach (var item in data.Where(x => x != null))   // TASK-714
            {
                try
                {
                    await UpdateAsync(item, storeDelegate, ct).ConfigureAwait(false);
                }
                catch (EntityNotFoundException ex)
                {
                    missing.AddRange(ex.Guids);
                }
            }
            EntityNotFoundException.ThrowIfAny(typeof(T), missing);
        }

        /// <inheritdoc />
        public virtual async Task UpdateAsync(
            Expression<Func<T, bool>> filter,
            Action<T> updateAction,
            CancellationToken ct = default)
        {
            // SH-M023 — read-then-loop, invisible to the connector guard; see the sync overload.
            RequireFilter(filter, "update", "UpdateAllAsync(updateAction)");
            // TASK-329: and RequireFilter only covers NULL. A filter that is present but reduces to every
            // row — the empty `NOT IN` of TASK-137 — passed straight through, and because this path emits
            // a SELECT followed by per-row UPDATEs keyed on the primary key, the connector's whole-table
            // guard never sees a conditionless statement either. Measured before the fix: 3 of 3 rows
            // rewritten, thrown=NONE, while this same store's Delete(filter) and
            // Update(filter, PropertyUpdate) both refused it at the connector.
            RequireBoundedFilter(filter, "update", "UpdateAllAsync(updateAction)");
            var items = (await ReadAsync(filter, null, null, null, ct).ConfigureAwait(false)).ToList();
            foreach (var item in items)
            {
                updateAction(item);
                // SH-M434 (TASK-170): a row deleted after the read no longer matches the filter, so it is skipped, as a
                // SQL UPDATE … WHERE skips it. Throwing left the earlier rows written and the later ones not.
                try { await UpdateAsync(item, ct: ct).ConfigureAwait(false); }
                catch (Exceptions.EntityNotFoundException) { }
            }
        }

        /// <inheritdoc />
        public virtual async Task UpdateAsync(
            Expression<Func<T, bool>> filter,
            PropertyUpdate<T> updates,
            CancellationToken ct = default)
        {
            RequireFilter(filter, "update");
            await UpdateInternalAsync(filter, updates, SQL.DataBase.IsExplicitAllRows(filter as LambdaExpression), ct).ConfigureAwait(false);
        }

        /// <inheritdoc cref="DataBaseBulkStore{DB, T}.UpdateAll(PropertyUpdate{T})"/>
        public virtual Task UpdateAllAsync(PropertyUpdate<T> updates, CancellationToken ct = default)
        {
            return UpdateInternalAsync(null, updates, allowAllRows: true, ct);
        }

        /// <summary>
        /// Applies <paramref name="updateAction"/> to EVERY row: the explicit all-rows door for the action form, the twin of
        /// <c>AbstractAsyncBulkStore.UpdateAllAsync(Action{T}, CancellationToken)</c> (TASK-330, the user's decision).
        /// Read-then-loop, as the filtered action overload.
        /// </summary>
        public virtual async Task UpdateAllAsync(Action<T> updateAction, CancellationToken ct = default)
        {
            var items = (await ReadAsync(null, null, null, null, ct).ConfigureAwait(false)).ToList();
            foreach (var item in items)
            {
                updateAction(item);
                // SH-M434 (TASK-170): a row deleted after the read is skipped, as in the filtered overload.
                try { await UpdateAsync(item, ct: ct).ConfigureAwait(false); }
                catch (Exceptions.EntityNotFoundException) { }
            }
        }

        /// <inheritdoc cref="DataBaseBulkStore{DB, T}.DeleteAll()"/>
        public virtual async Task DeleteAllAsync(CancellationToken ct = default)
        {
            await EnsureInitializedAsync(ct).ConfigureAwait(false);
            if (Connector == null) return;
            using var _tx = EnterTransactionScope();
            if (AsyncConnector != null)
                await AsyncConnector.DeleteAllAsync(typeof(T), ct).ConfigureAwait(false);
            else
                await Task.Run(() => Connector!.DeleteAll(typeof(T)), ct).ConfigureAwait(false);
        }

        /// <summary>
        /// TASK-329 — refuses a filter that <b>reduces</b> to every row on a destructive write.
        /// </summary>
        /// <remarks>
        /// This store does not derive from <c>AbstractAsyncBulkStore</c> (it implements
        /// <c>IAsyncBulkStore&lt;T&gt;</c> directly), so it did not inherit that class's guard and had
        /// none of its own. The door name is the part that genuinely differs: an async store has no
        /// <c>DeleteAll()</c>. TASK-861: the verdict is the connector guard's own condition-tree reduction
        /// (<c>DataBase.RequireBoundedFilter</c>), not the expression-level <c>BoundedFilterGuard</c>, which did not
        /// know an ordering against <c>null</c>.
        /// <para>
        /// Only the <c>Action&lt;T&gt;</c> overload needs this. The <c>PropertyUpdate&lt;T&gt;</c> and
        /// <c>Delete(filter)</c> overloads reach the connector, where SH-H002's <c>AddRequiredWhere</c>
        /// already refuses the same shape — measured, so this is not an assumption.
        /// </para>
        /// </remarks>
        private static void RequireBoundedFilter(Expression<Func<T, bool>>? filter, string operation, string? allRowsDoor = null)
        {
            // TASK-861: the condition tree the read executes decides, through the connector guard's own reduction.
            SQL.DataBase.RequireBoundedFilter(
                filter, operation, typeof(T).Name,
                allRowsDoor ?? (operation == "delete" ? "DeleteAllAsync()" : "UpdateAllAsync(updates)"));
        }

        /// <summary>
        /// Guards the filter-based destructive overloads. A null filter is refused rather than treated as
        /// "every row" — the parameter is already declared non-nullable, so this closes the gap between the
        /// declaration and the behaviour (SH-M023).
        /// </summary>
        private static void RequireFilter(Expression<Func<T, bool>> filter, string operation, string? allRowsDoor = null)
        {
            if (filter == null)
            {
                throw new ArgumentNullException(
                    nameof(filter),
                    $"A filter is required to {operation} {typeof(T).Name}: a missing filter would affect every "
                        + $"row. To target every row deliberately use {allRowsDoor ?? (operation == "delete" ? "DeleteAllAsync()" : "UpdateAllAsync(updates)")} "
                        + "or an explicit `x => true` filter.");
            }
        }

        /// <summary>
        /// Shared body of the filter overload and <see cref="UpdateAllAsync"/>.
        /// </summary>
        private async Task UpdateInternalAsync(
            Expression<Func<T, bool>>? filter,
            PropertyUpdate<T> updates,
            bool allowAllRows,
            CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(updates); // SH-L029: refused at the entry, not as a NullReferenceException later
            await EnsureInitializedAsync(ct).ConfigureAwait(false);
            if (Connector == null || updates.Assignments.Count == 0) return;
            using var _tx = EnterTransactionScope();

            var table = SQL.DataBase.LoadTable(typeof(T));
            // TASK-1028 correction: checked with this store's own mapping; the by-name funnel below cannot tell which of two
            // mappings of one table writes.
            Connector.RequireUtcWritable(table);
            var (fields, values) = PropertyUpdateSqlTranslator.Translate(updates, Connector);
            var conditions = SQL.DataBase.ParseConditionExpression(filter as LambdaExpression);
            if (AsyncConnector != null)
                await AsyncConnector.UpdateAsync(table.Name, fields, values, conditions, true, ct, allowAllRows).ConfigureAwait(false);
            else
                await Task.Run(() => Connector!.Update(table.Name, fields, values, conditions, true, allowAllRows), ct).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public virtual async Task DeleteAsync(
            IEnumerable<T> data,
            CancellationToken ct = default)
        {
            await EnsureInitializedAsync(ct).ConfigureAwait(false);
            await AtomicallyAsync(() => DeleteCoreAsync(data, ct), ct).ConfigureAwait(false);
        }

        /// <summary>
        /// Core bulk delete implementation. Override in concrete stores for provider-specific behavior.
        /// </summary>
        protected virtual async Task DeleteCoreAsync(
            IEnumerable<T> data,
            CancellationToken ct = default)
        {
            foreach (var item in data.Where(x => x != null))   // TASK-714
            {
                await DeleteAsync(item, ct).ConfigureAwait(false);
            }
        }

        /// <inheritdoc />
        public virtual async Task DeleteAsync(
            Expression<Func<T, bool>> filter,
            CancellationToken ct = default)
        {
            RequireFilter(filter, "delete");
            if (SQL.DataBase.IsExplicitAllRows(filter as LambdaExpression))
            {
                await DeleteAllAsync(ct).ConfigureAwait(false);
                return;
            }
            await EnsureInitializedAsync(ct).ConfigureAwait(false);
            if (Connector == null) return;
            using var _tx = EnterTransactionScope();
            if (AsyncConnector != null)
                await AsyncConnector.DeleteAsync(typeof(T), filter as LambdaExpression, ct).ConfigureAwait(false);
            else
                await Task.Run(() => Connector!.Delete(typeof(T), filter as LambdaExpression), ct).ConfigureAwait(false);
        }

        #endregion

        #region Aggregation

        /// <summary>
        /// Executes an aggregation query using SQL GROUP BY.
        /// </summary>
        /// <remarks>SH-L025: virtual, so a provider with its own GROUP BY handling can override it.</remarks>
        public virtual async Task<IReadOnlyList<AggregateResult>> AggregateAsync(
            AggregateQuery<T> query,
            CancellationToken ct = default)
        {
            await EnsureInitializedAsync(ct).ConfigureAwait(false);
            if (Connector == null)
                return Array.Empty<AggregateResult>();
            using var _tx = EnterTransactionScope();

            // SH-M034 (TASK-170): a connector without the async API answered no groups at all; every other async path
            // falls back to the sync one, and so does this.
            if (AsyncConnector == null)
                return await Task.Run(() => (IReadOnlyList<AggregateResult>)Connector.SelectAggregate(typeof(T), query).ToList().AsReadOnly(), ct).ConfigureAwait(false);

            var results = new List<AggregateResult>();
            await foreach (var row in AsyncConnector.SelectAggregateAsync(typeof(T), query, ct))
            {
                results.Add(row);
            }
            return results.AsReadOnly();
        }

        #endregion
    }
}
