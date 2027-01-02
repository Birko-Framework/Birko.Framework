using System;
using Birko.Data.Exceptions;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;

namespace Birko.Data.Stores
{
    /// <summary>
    /// Provides a base implementation for async bulk data stores.
    /// Extends <see cref="AbstractAsyncStore{T}"/> with bulk operation capabilities.
    /// </summary>
    /// <typeparam name="T">The type of entity, must inherit from <see cref="Models.AbstractModel"/>.</typeparam>
    public abstract class AbstractAsyncBulkStore<T> : AbstractAsyncStore<T>, IAsyncBulkStore<T>
        where T : Models.AbstractModel
    {
        #region Constructors and Initialization

        /// <summary>
        /// Initializes a new instance of the AbstractAsyncBulkStore class.
        /// </summary>
        public AbstractAsyncBulkStore()
        {
        }

        #endregion

        #region Core CRUD Operations - Bulk

        /// <inheritdoc />
        public virtual async Task CreateAsync(
            IEnumerable<T> data,
            StoreDataDelegate<T>? storeDelegate = null,
            CancellationToken ct = default)
        {
            await EnsureInitializedAsync(ct).ConfigureAwait(false);
            try
            {
                await CreateCoreAsync(data, storeDelegate, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not Birko.Data.Exceptions.StoreUniqueViolationException && IsDuplicateKeyException(ex))
            {
                throw Birko.Data.Exceptions.StoreException.DuplicateCreate(typeof(T), ex);
            }
        }

        /// <summary>
        /// Core bulk create implementation. Override in concrete stores.
        /// </summary>
        protected abstract Task CreateCoreAsync(
            IEnumerable<T> data,
            StoreDataDelegate<T>? storeDelegate = null,
            CancellationToken ct = default);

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
        /// Core bulk read implementation. Override in concrete stores.
        /// </summary>
        protected abstract Task<IEnumerable<T>> ReadCoreAsync(
            Expression<Func<T, bool>>? filter = null,
            OrderBy<T>? orderBy = null,
            int? limit = null,
            int? offset = null,
            CancellationToken ct = default);

        /// <inheritdoc />
        public virtual async Task<IEnumerable<T>> ReadAsync(CancellationToken ct = default)
        {
            return await ReadAsync(null, null, null, null, ct).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public virtual Task<T?> ReadFirstAsync(Expression<Func<T, bool>>? filter = null, CancellationToken ct = default)
        {
            // base = AbstractAsyncStore<T> — resolves to the single-result ReadAsync(filter, ct) the bulk overload hides here.
            return base.ReadAsync(filter, ct);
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
                await UpdateCoreAsync(data, storeDelegate, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not Birko.Data.Exceptions.StoreUniqueViolationException && IsDuplicateKeyException(ex))
            {
                // TASK-632: an update colliding with a unique index is recognisable on every provider, as a create is.
                throw Birko.Data.Exceptions.StoreException.UniqueViolation(typeof(T), ex);
            }
        }

        /// <summary>
        /// Core bulk update implementation. Override in concrete stores.
        /// </summary>
        protected abstract Task UpdateCoreAsync(
            IEnumerable<T> data,
            StoreDataDelegate<T>? storeDelegate = null,
            CancellationToken ct = default);

        /// <inheritdoc />
        public virtual Task UpdateAsync(
            Expression<Func<T, bool>> filter,
            PropertyUpdate<T> updates,
            CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(updates); // SH-L029: refused at the entry, not as a NullReferenceException later
        // TASK-1191: the guards and the lazy-init gate run here, once; a store's native write overrides the protected seam
        // below. Each native write used to override this public method and copy the guards (about eighteen copies).
            RequireFilter(filter, "update");
            RequireBoundedFilter(filter, "update");
            return Gated();

            async Task Gated()
            {
                await EnsureInitializedAsync(ct).ConfigureAwait(false);
                // SH-M032 (TASK-170): nothing to assign rewrote every matched row anyway (UpdatedAt, audit, versions).
                if (updates.Assignments.Count == 0) return;
                await UpdateCoreAsync(filter, updates, ct).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// TASK-1191: the write behind the filtered <c>UpdateAsync(filter, PropertyUpdate)</c>, after its guards and the gate.
        /// By default every match is read and the assignments applied in memory. A store with a native bulk update overrides
        /// this (translating every assignment through <c>Match</c>), never the public method.
        /// </summary>
        protected virtual Task UpdateCoreAsync(Expression<Func<T, bool>> filter, PropertyUpdate<T> updates, CancellationToken ct)
            => UpdateCoreAsync(filter, entity => updates.ApplyTo(entity), ct);

        /// <inheritdoc />
        public virtual async Task UpdateAsync(
            Expression<Func<T, bool>> filter,
            Action<T> updateAction,
            CancellationToken ct = default)
        {
            RequireFilter(filter, "update", "UpdateAllAsync(updateAction)");
            RequireBoundedFilter(filter, "update", "UpdateAllAsync(updateAction)");
            await EnsureInitializedAsync(ct).ConfigureAwait(false);   // TASK-1191
            await UpdateCoreAsync(filter, updateAction, ct).ConfigureAwait(false);
        }

        /// <summary>
        /// TASK-1191: the write behind the filtered <c>UpdateAsync(filter, Action)</c>, after its guards and the gate. By
        /// default the matches (<see cref="ReadWriteTargetsAsync"/>) are read, changed and written back one by one.
        /// </summary>
        protected virtual async Task UpdateCoreAsync(Expression<Func<T, bool>> filter, Action<T> updateAction, CancellationToken ct)
        {
            var items = (await ReadWriteTargetsAsync(filter, ct).ConfigureAwait(false)).ToList();
            foreach (var item in items)
            {
                updateAction(item);
                // SH-M434 (TASK-170): a row deleted after the read no longer matches the filter, so it is skipped, as a
                // SQL UPDATE … WHERE skips it. Throwing left the earlier rows written and the later ones not.
                try { await UpdateAsync(item, ct: ct).ConfigureAwait(false); }
                catch (EntityNotFoundException) { }
            }
        }

        /// <inheritdoc />
        public virtual async Task DeleteAsync(
            IEnumerable<T> data,
            CancellationToken ct = default)
        {
            await EnsureInitializedAsync(ct).ConfigureAwait(false);
            await DeleteCoreAsync(data, ct).ConfigureAwait(false);
        }

        /// <summary>
        /// Core bulk delete implementation. Override in concrete stores.
        /// </summary>
        protected abstract Task DeleteCoreAsync(
            IEnumerable<T> data,
            CancellationToken ct = default);

        /// <inheritdoc />
        public virtual async Task DeleteAsync(
            Expression<Func<T, bool>> filter,
            CancellationToken ct = default)
        {
            RequireFilter(filter, "delete");
            RequireBoundedFilter(filter, "delete");
            await EnsureInitializedAsync(ct).ConfigureAwait(false);   // TASK-1191
            await DeleteCoreAsync(filter, ct).ConfigureAwait(false);
        }

        /// <summary>
        /// TASK-1191: the write behind the filtered <c>DeleteAsync(filter)</c>, after its guards and the gate. By default the
        /// matches (<see cref="ReadWriteTargetsAsync"/>) are read and deleted. A store with a native bulk delete overrides
        /// this, never the public method.
        /// </summary>
        protected virtual async Task DeleteCoreAsync(Expression<Func<T, bool>> filter, CancellationToken ct)
            => await DeleteAsync((await ReadWriteTargetsAsync(filter, ct).ConfigureAwait(false)).ToList(), ct).ConfigureAwait(false);

        /// <inheritdoc cref="AbstractBulkStore{T}.UpdateAll(PropertyUpdate{T})"/>
        public virtual Task UpdateAllAsync(PropertyUpdate<T> updates, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(updates); // SH-L029: refused at the entry, not as a NullReferenceException later
            if (updates.Assignments.Count == 0) return Task.CompletedTask; // SH-M032 (TASK-170)
            return UpdateAllAsync(entity => updates.ApplyTo(entity), ct);
        }

        /// <inheritdoc cref="AbstractBulkStore{T}.UpdateAll(PropertyUpdate{T})"/>
        public virtual async Task UpdateAllAsync(Action<T> updateAction, CancellationToken ct = default)
        {
            var items = (await ReadWriteTargetsAsync(null, ct).ConfigureAwait(false)).ToList();
            foreach (var item in items)
            {
                updateAction(item);
                // SH-M434 (TASK-170): a row deleted after the read no longer matches the filter, so it is skipped, as a
                // SQL UPDATE … WHERE skips it. Throwing left the earlier rows written and the later ones not.
                try { await UpdateAsync(item, ct: ct).ConfigureAwait(false); }
                catch (EntityNotFoundException) { }
            }
        }

        /// <inheritdoc cref="AbstractBulkStore{T}.DeleteAll()"/>
        public virtual async Task DeleteAllAsync(CancellationToken ct = default)
        {
            var items = (await ReadWriteTargetsAsync(null, ct).ConfigureAwait(false)).ToList();
            await DeleteAsync(items, ct).ConfigureAwait(false);
        }

        /// <summary>
        /// Guards the filter-based destructive overloads.
        /// </summary>
        /// <remarks>
        /// <para><b>SH-M023.</b> These overloads declare <c>filter</c> non-nullable and then never checked it.
        /// They are read-then-loop — <c>Delete(null!)</c> called <c>Read(null, ...)</c>, where a null filter
        /// legitimately means <i>read everything</i>, and deleted the entire result. Because every statement
        /// they issue is per-row and therefore carries its own key, no backend query guard can see this: the
        /// damage is "affected every row", never "a statement with no predicate". So it has to be refused
        /// here, at the boundary where the intent is still visible.</para>
        /// <para>Deliberately an <see cref="ArgumentNullException"/>: the caller passed null for a parameter
        /// declared non-nullable. Wanting every row is expressed by the <c>*All</c> methods instead.</para>
        /// </remarks>
        /// <summary>
        /// TASK-1167: the read that finds the targets of a filtered or all-rows write (<c>Update(filter, …)</c>,
        /// <c>UpdateAll</c>, <c>Delete(filter)</c>, <c>DeleteAll</c>): <paramref name="filter"/>, or every row when null. It is
        /// the ordinary read here. A backend whose reads can lag its writes (RavenDB answers from an index that may not have
        /// caught up) overrides it, because a write that misses a target changes nothing and reports success (rule 22).
        /// </summary>
        protected virtual Task<IEnumerable<T>> ReadWriteTargetsAsync(Expression<Func<T, bool>>? filter, CancellationToken ct)
            => filter == null ? ReadAsync(ct) : ReadAsync(filter, null, null, null, ct);

        protected static void RequireFilter(Expression<Func<T, bool>> filter, string operation, string? allRowsDoor = null)
        {
            if (filter == null)
            {
                throw new ArgumentNullException(
                    nameof(filter),
                    $"A filter is required to {operation} {typeof(T).Name}: a missing filter would affect every "
                        + $"row. To target every row deliberately use {allRowsDoor ?? (operation == "delete" ? "DeleteAllAsync()" : "UpdateAllAsync(updates)")}.");
            }
        }

        /// <inheritdoc cref="AbstractBulkStore{T}.RequireBoundedFilter(Expression{Func{T, bool}}, string)"/>
        protected static void RequireBoundedFilter(Expression<Func<T, bool>>? filter, string operation, string? allRowsDoor = null)
        {
            // TASK-329: the rule itself lives in ONE place now. This used to be an inline copy, and
            // its twin in the other hierarchy was a second — which is how the SQL bulk stores, which
            // derive from neither, ended up with none at all and rewrote whole tables silently.
            // Only the door name differs per caller, so only the door name is passed.
            Data.Expressions.BoundedFilterGuard.Require(
                filter, operation, typeof(T).Name,
                allRowsDoor ?? (operation == "delete" ? "DeleteAllAsync()" : "UpdateAllAsync(updates)"));
        }


        #endregion
    }
}
