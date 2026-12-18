using System;
using Birko.Data.Exceptions;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;

using Birko.Data.Stores;
using Birko.Configuration;
using Birko.Serialization;
using Birko.Serialization.Xml;

namespace Birko.Data.XML.Stores
{
    /// <summary>
    /// Abstract base class for async XML file-based data stores with bulk operations.
    /// </summary>
    /// <typeparam name="T">The type of entity, must inherit from <see cref="Models.AbstractModel"/>.</typeparam>
    public abstract class AbstractAsyncXmlStore<T> : AbstractAsyncBulkStore<T>, IAsyncAggregatableStore<T>
        where T : Models.AbstractModel
    {
        #region Fields and Properties

        /// <summary>
        /// The in-memory cache of items.
        /// </summary>
        protected Dictionary<Guid, T> _items = new();

        /// <summary>
        /// The files the last load skipped because they could not be read (TASK-1097): a re-read after a failed write that
        /// skips a file the load before it read is not trusted, since that batch would be deleted by the next save.
        /// </summary>
        protected HashSet<string> SkippedFiles = new();

        /// <summary>
        /// Whether the backing file(s) have been loaded into <see cref="_items"/>. CR-M182: tracked
        /// explicitly rather than inferred from <c>_items.Count == 0</c>, so a store that legitimately
        /// holds zero rows (empty file, or after all rows deleted) does not re-read the disk on every
        /// read/count/aggregate call. Reset to false when the store is destroyed so a later re-init reloads.
        /// </summary>
        protected bool _loaded;

        /// <summary>
        /// The XML serializer instance.
        /// </summary>
        protected ISerializer _serializer;

        #endregion

        #region Constructors and Initialization

        /// <summary>
        /// Initializes a new instance of the AbstractAsyncXmlStore class with an XML serializer.
        /// </summary>
        /// <param name="serializer">The XML serializer to use. If null, creates a default SystemXmlSerializer.</param>
        protected AbstractAsyncXmlStore(ISerializer? serializer = null)
        {
            _serializer = serializer ?? new SystemXmlSerializer(
                new System.Xml.XmlWriterSettings
                {
                    Indent = true,
                    OmitXmlDeclaration = false
                });
        }

        #endregion

        #region Core CRUD Operations - Single Item

        protected sealed override Task<T?> ReadCoreAsync(Expression<Func<T, bool>>? filter = null, CancellationToken ct = default)
            => ExclusiveAsync(() => ReadCoreLockedAsync(filter, ct), ct);

        /// <inheritdoc />
        protected virtual async Task<T?> ReadCoreLockedAsync(Expression<Func<T, bool>>? filter = null, CancellationToken ct = default)
        {
            await EnsureDataLoadedAsync(ct);
            var found = _items?.Values.Where(x => filter?.Compile()?.Invoke(x) ?? true)?.FirstOrDefault();
            return found == null ? null : Snapshot(found);
        }

        protected sealed override Task<Guid> CreateCoreAsync(T data, StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
            => ExclusiveAsync(() => CreateCoreLockedAsync(data, storeDelegate, ct), ct);

        /// <inheritdoc />
        protected virtual async Task<Guid> CreateCoreLockedAsync(T data, StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
        {
            EnsureWritable();
            await EnsureDataLoadedAsync(ct);

            if (data == null) return Guid.Empty;

            data.EnsureGuid();
            data = StoreDelegates.Apply(storeDelegate, data);
            var stored = Snapshot(data);
            // TASK-625: refused with the shared StoreException (Add threw ArgumentException).
            await WriteThroughAsync(new[] { data.Guid!.Value }, () => StoredKeyGuard.AddNew(_items, new[] { stored }), ct);

            return data.Guid.Value;
        }

        protected sealed override Task UpdateCoreAsync(T data, StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
            => ExclusiveAsync(() => UpdateCoreLockedAsync(data, storeDelegate, ct), ct);

        /// <inheritdoc />
        protected virtual async Task UpdateCoreLockedAsync(T data, StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
        {
            EnsureWritable();
            await EnsureDataLoadedAsync(ct);

            // SH-M306 (TASK-555): an update of an entity that is not stored throws instead of writing nothing.
            if (data?.Guid == null || !(_items?.ContainsKey(data.Guid.Value) ?? false))
            {
                throw new EntityNotFoundException(typeof(T), data?.Guid);
            }
            data = StoreDelegates.Apply(storeDelegate, data);
            var stored = Snapshot(data);
            await WriteThroughAsync(new[] { data.Guid!.Value }, () =>
            {
                // Checked again in the write's turn: a delete that ran since the check above is not undone by an insert.
                if (!_items.ContainsKey(stored.Guid!.Value)) throw new EntityNotFoundException(typeof(T), stored.Guid);
                _items[stored.Guid!.Value] = stored;
            }, ct);
        }

        protected sealed override Task DeleteCoreAsync(T data, CancellationToken ct = default)
            => ExclusiveAsync(() => DeleteCoreLockedAsync(data, ct), ct);

        /// <inheritdoc />
        protected virtual async Task DeleteCoreLockedAsync(T data, CancellationToken ct = default)
        {
            EnsureWritable();
            await EnsureDataLoadedAsync(ct);

            if (data?.Guid != null && (_items?.ContainsKey(data.Guid.Value) ?? false))
            {
                var id = data.Guid.Value;
                await WriteThroughAsync(new[] { id }, () => _items.Remove(id), ct);
            }
        }

        #endregion

        #region Query and Count Operations

        protected sealed override Task<long> CountCoreAsync(Expression<Func<T, bool>>? filter = null, CancellationToken ct = default)
            => ExclusiveAsync(() => CountCoreLockedAsync(filter, ct), ct);

        /// <inheritdoc />
        protected virtual async Task<long> CountCoreLockedAsync(Expression<Func<T, bool>>? filter = null, CancellationToken ct = default)
        {
            await EnsureDataLoadedAsync(ct);
            return _items?.Where(x => filter?.Compile()?.Invoke(x.Value) ?? true)?.Count() ?? 0;
        }

        #endregion

        #region Data Persistence

        /// <summary>
        /// Ensures that data has been loaded from the file.
        /// </summary>
        /// <param name="ct">Cancellation token.</param>
        protected virtual async Task EnsureDataLoadedAsync(CancellationToken ct)
        {
            if (!_loaded)
            {
                await LoadDataAsync(ct);
                _loaded = true;
            }
        }

        /// <summary>
        /// Loads data from the XML file asynchronously.
        /// </summary>
        /// <param name="ct">Cancellation token.</param>

        /// <summary>
        /// Refuses a write this store cannot persist. Called as the first statement of every write
        /// seam, before anything is mutated.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Measured on the shipped code: an unconfigured store accepted a create, returned a real
        /// Guid and reported <c>Count == 1</c>, and wrote nothing to disk — on every file store, both
        /// twins, both formats. The persistence methods each opened with a guard that <c>return</c>ed
        /// when there was no path or name, so the failure was reported as success. That is
        /// § Conventions' rule exactly: a write that cannot be applied must never report success.
        /// </para>
        /// <para>
        /// The default is a no-op because this base cannot see settings — they are declared one level
        /// down, in the class that owns <c>SetSettings</c>. That class supplies the check once for its
        /// whole family, so the separate- and batch-file stores below it inherit it.
        /// </para>
        /// <para>
        /// ⚠ First statement, not last. A guard that runs after the in-memory dictionary is updated
        /// still throws the right exception and still leaves the store holding a row no file backs —
        /// a caller that catches the refusal is then worse off than one that never tried.
        /// </para>
        /// </remarks>
        protected virtual void EnsureWritable()
        {
        }

        /// <summary>
        /// A detached copy of <paramref name="item"/>, through this store's serializer as the declared type — what the file
        /// would hand back (TASK-1097, the user's decision, as the in-memory store's SH-M311). The cache keeps copies and
        /// reads hand out copies, so a caller's change to an entity it created or read never changes the store without a
        /// write, and the filtered update's action runs on a copy.
        /// </summary>
        protected virtual T Snapshot(T item)
            => (T)(_serializer.Deserialize(_serializer.Serialize<T>(item), typeof(T))
                   ?? throw new InvalidOperationException($"A {typeof(T).Name} did not survive a round trip through the store's serializer."));

        /// <summary>
        /// Applies <paramref name="change"/> to the cache and writes it; if the write throws, the cache is re-read from the
        /// files, so it holds exactly what they do (TASK-1097) — also after a save of several files (separate, batch) that
        /// failed partway, with some of them written. If the re-read fails too, the entries under <paramref name="keys"/>
        /// are put back as they were. A change that throws (a refused duplicate) writes nothing, reads nothing and leaves
        /// the cache as it found it.
        /// </summary>
        protected async Task WriteThroughAsync(IEnumerable<Guid> keys, Action change, CancellationToken ct)
        {
            var before = keys.Distinct().Select(k => (Key: k, Had: _items.TryGetValue(k, out var v), Value: v)).ToList();
            var heldBefore = _items.Count;
            var touched = before.Select(b => b.Key).ToHashSet();
            var untouched = _items.Keys.Where(k => !touched.Contains(k)).ToList();
            // A change that throws (a refused duplicate: the guard refuses the whole batch before adding any) has changed
            // nothing, so it is outside the recovery below — which re-reads the files, only for a write that failed.
            change();
            try
            {
                await SaveDataAsync(ct);
                // A successful save rewrote the store's files from the cache, so a file the last load skipped may now hold
                // entities: the baseline is cleared, and a later re-read that cannot read a file falls back to the restore.
                SkippedFiles = new();
            }
            catch
            {
                if (!await ReloadAfterFailedWriteAsync(heldBefore, untouched))
                {
                    foreach (var (key, had, value) in before)
                    {
                        if (had) _items[key] = value!;
                        else _items.Remove(key);
                    }
                    // A multi-file save may have landed some files: the cache is then behind them until the next
                    // save, which rewrites every file from it — undoing on disk the write the caller was told failed.
                }
                throw;
            }
        }

        /// <summary>
        /// Every operation on this store takes turns (TASK-1097, the user's decision): the cache is a plain dictionary, and the
        /// store factory caches stores, so one is shared between callers — a read during a write, or a failed write's re-read,
        /// was a race. Lifecycle calls (Init, Destroy, settings) are not gated: run them before or after the store is shared.
        /// An operation's own work calls the <c>…Locked</c> methods; a callback into the store from its delegates re-enters.
        /// </summary>
        private readonly SemaphoreSlim _gate = new(1, 1);

        /// <summary>
        /// The turn that holds the gate, and the turn the current flow belongs to: a store delegate or filter that calls back
        /// into this store runs in the turn it is part of, as the sync stores' <c>lock</c> lets the same thread back in
        /// (TASK-1097's merge gate: a <see cref="SemaphoreSlim"/> is not re-entrant, and such a call waited forever). Each
        /// turn is its own object, so a task started during a turn and running after it no longer matches and waits.
        /// A task forked during a turn shares it until the turn ends (an <see cref="AsyncLocal{T}"/> cannot tell a forked
        /// child from the call chain): a callback that starts parallel work on the same store is not protected — as with the
        /// sync stores, whose <c>lock</c> would deadlock instead.
        /// </summary>
        private object? _currentTurn;
        private readonly AsyncLocal<object?> _flowTurn = new();

        private async Task<TResult> ExclusiveAsync<TResult>(Func<Task<TResult>> work, CancellationToken ct)
        {
            var flow = _flowTurn.Value;
            if (flow != null && ReferenceEquals(flow, Volatile.Read(ref _currentTurn))) return await work();
            await _gate.WaitAsync(ct);
            var turn = new object();
            Volatile.Write(ref _currentTurn, turn);
            _flowTurn.Value = turn;   // set within this method: it flows into the work, never back to the caller
            try { return await work(); }
            finally
            {
                Volatile.Write(ref _currentTurn, null);
                _flowTurn.Value = null;
                _gate.Release();
            }
        }

        private Task ExclusiveAsync(Func<Task> work, CancellationToken ct)
            => ExclusiveAsync(async () => { await work(); return true; }, ct);

        /// <summary>
        /// Re-reads the cache from the files after a failed write; false, with the cache as it was, if that fails.
        /// <paramref name="heldBefore"/> is how many entities the cache held before the write's change, and
        /// <paramref name="untouched"/> the ones it held that the write did not touch, which must all read back.
        /// </summary>
        private async Task<bool> ReloadAfterFailedWriteAsync(int heldBefore, IReadOnlyCollection<Guid> untouched)
        {
            var skippedBefore = SkippedFiles;
            var kept = _items;
            try
            {
                _items = new();
                await LoadDataAsync(CancellationToken.None);
                // The loaders read a missing (or unreachable) file or directory as an empty store. After a failed write that
                // is far likelier a share or drive that dropped than a store emptied, and accepting it would let the next
                // save delete every record — so an empty re-read of a cache that held entities is no answer.
                if (_items.Count == 0 && heldBefore > 0)   // held before the change: a delete of the last entity is not an empty store
                    throw new IOException("The store's files read back as empty after a failed write; the cache is kept.");
                // Every entity the write did not touch must read back: a batch save that failed partway can leave an entity
                // that moved between batch files in neither, and accepting that would let the next save drop it for good.
                var missing = untouched.Where(k => !_items.ContainsKey(k)).Take(5).ToList();
                if (missing.Count > 0)
                    throw new IOException($"Entities the failed write did not touch did not read back ({string.Join(", ", missing)}); the cache is kept.");
                // A loader skips a file it cannot read. One the load before skipped too (corrupt, foreign) holds nothing the
                // cache had; one skipped only now — compared by path, not count — may be the batch still locked by the
                // failure, and a cache missing its entities would let the next save delete its file: no answer.
                var lost = SkippedFiles.Except(skippedBefore).ToList();
                if (lost.Count > 0)
                    throw new IOException($"{lost.Count} file(s) that loaded before could not be read back: {string.Join(", ", lost)}.");
                return true;
            }
            catch
            {
                _items = kept;
                SkippedFiles = skippedBefore;
                return false;
            }
        }

        protected abstract Task LoadDataAsync(CancellationToken ct);

        /// <summary>
        /// Saves data to the XML file asynchronously.
        /// </summary>
        /// <param name="ct">Cancellation token.</param>
        protected abstract Task SaveDataAsync(CancellationToken ct);

        /// <summary>
        /// Deserializes data from a stream asynchronously using the configured serializer.
        /// </summary>
        /// <typeparam name="TData">Type of data to deserialize.</typeparam>
        /// <param name="stream">The stream to read from.</param>
        /// <param name="ct">Cancellation token.</param>
        /// <returns>The deserialized data.</returns>
        protected async Task<TData?> ReadFromStreamAsync<TData>(Stream stream, CancellationToken ct)
        {
            return await _serializer.DeserializeAsync<TData>(stream, ct);
        }

        /// <summary>
        /// Serializes data to a stream asynchronously using the configured serializer.
        /// </summary>
        /// <typeparam name="TData">Type of data to serialize.</typeparam>
        /// <param name="stream">The stream to write to.</param>
        /// <param name="data">The data to serialize.</param>
        /// <param name="ct">Cancellation token.</param>
        protected async Task WriteToStreamAsync<TData>(Stream stream, TData data, CancellationToken ct)
        {
            await _serializer.SerializeAsync(stream, data, ct);
        }

        /// <summary>
        /// Deserializes data from a stream using the configured serializer.
        /// </summary>
        /// <typeparam name="TData">Type of data to deserialize.</typeparam>
        /// <param name="stream">The stream to read from.</param>
        /// <returns>The deserialized data.</returns>
        protected TData? ReadFromStream<TData>(Stream stream)
        {
            return _serializer.Deserialize<TData>(stream);
        }

        /// <summary>
        /// Serializes data to a stream using the configured serializer.
        /// </summary>
        /// <typeparam name="TData">Type of data to serialize.</typeparam>
        /// <param name="stream">The stream to write to.</param>
        /// <param name="data">The data to serialize.</param>
        protected void WriteToStream<TData>(Stream stream, TData data)
        {
            _serializer.Serialize(stream, data);
        }

        #endregion

        #region Core CRUD Operations - Bulk

        /// <summary>
        /// Reads all entities from XML storage.
        /// </summary>
        public override async Task<IEnumerable<T>> ReadAsync(CancellationToken ct = default)
        {
            return await ReadAsync(null, null, null, null, ct);
        }

        protected sealed override Task<IEnumerable<T>> ReadCoreAsync(
            Expression<Func<T, bool>>? filter = null,
            OrderBy<T>? orderBy = null,
            int? limit = null,
            int? offset = null,
            CancellationToken ct = default)
            => ExclusiveAsync(() => ReadCoreLockedAsync(filter, orderBy, limit, offset, ct), ct);

        /// <inheritdoc />
        protected virtual async Task<IEnumerable<T>> ReadCoreLockedAsync(
            Expression<Func<T, bool>>? filter = null,
            OrderBy<T>? orderBy = null,
            int? limit = null,
            int? offset = null,
            CancellationToken ct = default)
        {
            await EnsureDataLoadedAsync(ct);
            var query = _items.Values.Where(x => filter?.Compile()?.Invoke(x) ?? true);

            if (orderBy != null && orderBy.Fields.Count > 0)
            {
                query = OrderByHelper.ApplyTo(query, orderBy);
            }

            if (offset.HasValue)
            {
                query = query.Skip(offset.Value);
            }

            if (limit.HasValue)
            {
                query = query.Take(limit.Value);
            }

            return [.. query.Select(Snapshot)];
        }

        protected sealed override Task CreateCoreAsync(IEnumerable<T> data, StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
            => ExclusiveAsync(() => CreateCoreLockedAsync(data, storeDelegate, ct), ct);

        /// <inheritdoc />
        protected virtual async Task CreateCoreLockedAsync(IEnumerable<T> data, StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
        {
            EnsureWritable();
            await EnsureDataLoadedAsync(ct);

            if (data == null) return;

            var pending = new List<T>();
            foreach (var itemSource in data.Where(x => x != null))
            {
                var item = itemSource;
                item.EnsureGuid();
                item = StoreDelegates.Apply(storeDelegate, item);
                pending.Add(Snapshot(item));
            }
            // TASK-567: a Guid already stored refuses the whole batch; nothing is written.
            await WriteThroughAsync(pending.Select(p => p.Guid!.Value), () => StoredKeyGuard.AddNew(_items, pending), ct);
        }

        protected sealed override Task UpdateCoreAsync(IEnumerable<T> data, StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
            => ExclusiveAsync(() => UpdateCoreLockedAsync(data, storeDelegate, ct), ct);

        /// <inheritdoc />
        protected virtual async Task UpdateCoreLockedAsync(IEnumerable<T> data, StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
        {
            EnsureWritable();
            await EnsureDataLoadedAsync(ct);
            if (data == null) return;

            // TASK-555: an entity that is not stored is reported, not skipped — the stored ones are still written.
            var missing = new List<Guid>();
            var replacements = new List<T>();
            foreach (var itemSource in data.Where(x => x != null))
            {
                var item = itemSource;
                // It wrote every item, stored or not — a bulk Update that silently created entities.
                // TASK-719: an entity with no Guid is reported too, as the sync store does; it was skipped (measured).
                if (item.Guid == null || !_items.ContainsKey(item.Guid.Value))
                {
                    missing.Add(item.Guid ?? Guid.Empty);
                    continue;
                }
                item = StoreDelegates.Apply(storeDelegate, item);
                replacements.Add(Snapshot(item));
            }

            await WriteThroughAsync(replacements.Select(r => r.Guid!.Value), () =>
            {
                foreach (var r in replacements)
                    {
                        // Checked again in the write's turn: one deleted since the check above is reported, not re-inserted.
                        if (_items.ContainsKey(r.Guid!.Value)) _items[r.Guid!.Value] = r;
                        else missing.Add(r.Guid!.Value);
                    }
            }, ct);
            if (missing.Count > 0)
            {
                throw new EntityNotFoundException(typeof(T), missing);
            }
        }

        protected sealed override Task DeleteCoreAsync(IEnumerable<T> data, CancellationToken ct = default)
            => ExclusiveAsync(() => DeleteCoreLockedAsync(data, ct), ct);

        /// <inheritdoc />
        protected virtual async Task DeleteCoreLockedAsync(IEnumerable<T> data, CancellationToken ct = default)
        {
            EnsureWritable();
            await EnsureDataLoadedAsync(ct);
            if (data == null) return;

            var ids = data.Where(x => x != null && x.Guid.HasValue).Select(x => x.Guid!.Value).ToList();
            await WriteThroughAsync(ids, () =>
            {
                foreach (var id in ids) _items.Remove(id);
            }, ct);
        }

        /// <summary>
        /// TASK-1097's merge gate: reads hand out copies, so the base's filtered update — a read in one turn, a write in
        /// another — let two concurrent increments land as one. Here the read, the action on the copies and the write are
        /// one turn of the store's gate, so a <c>PropertyUpdate</c> increment is not lost.
        /// </summary>
        public override async Task UpdateAsync(Expression<Func<T, bool>> filter, Action<T> updateAction, CancellationToken ct = default)
        {
            RequireFilter(filter, "update", "UpdateAllAsync(updateAction)");
            RequireBoundedFilter(filter, "update", "UpdateAllAsync(updateAction)");
            await UpdateInOneTurnAsync(filter, updateAction, ct);
        }

        /// <inheritdoc cref="UpdateAsync(Expression{Func{T, bool}}, Action{T}, CancellationToken)"/>
        public override Task UpdateAllAsync(Action<T> updateAction, CancellationToken ct = default)
            => UpdateInOneTurnAsync(null, updateAction, ct);

        private async Task UpdateInOneTurnAsync(Expression<Func<T, bool>>? filter, Action<T> updateAction, CancellationToken ct)
        {
            ArgumentNullException.ThrowIfNull(updateAction);
            await EnsureInitializedAsync(ct);
            await ExclusiveAsync(async () =>
            {
                var items = (await ReadCoreLockedAsync(filter, null, null, null, ct)).ToList();
                foreach (var item in items) updateAction(item);
                // SH-M434 (TASK-170): a row deleted since the read (a callback re-entering the turn) is skipped, as SQL's
                // UPDATE … WHERE skips it; the rows still stored are written.
                if (items.Count > 0)
                {
                    try { await UpdateCoreLockedAsync(items, null, ct); }
                    catch (EntityNotFoundException) { }
                }
            }, ct);
        }

        #endregion

        #region Aggregation

        /// <summary>
        /// Executes an aggregation query over the in-memory items using LINQ.
        /// </summary>
        public async Task<IReadOnlyList<AggregateResult>> AggregateAsync(
            AggregateQuery<T> query,
            CancellationToken ct = default)
        {
            await EnsureInitializedAsync(ct);   // TASK-1003: the TASK-812 gate, as every read; this only loaded, so it answered an empty list on an unconfigured store.
            return await ExclusiveAsync(async () =>
            {
                await EnsureDataLoadedAsync(ct);
                return await AggregateHelper.LinqAggregateAsync(_items.Values, query, ct);
            }, ct);
        }

        #endregion
    }
}
