using System;
using Birko.Data.Exceptions;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Linq.Expressions;

using Birko.Data.Stores;
using Birko.Configuration;
using Birko.Serialization;
using Birko.Serialization.Xml;

namespace Birko.Data.XML.Stores
{
    /// <summary>
    /// Abstract base class for synchronous XML file-based data stores with bulk operations.
    /// </summary>
    /// <typeparam name="T">The type of entity, must inherit from <see cref="Models.AbstractModel"/>.</typeparam>
    public abstract class AbstractXmlStore<T> : AbstractBulkStore<T>, IAggregatableStore<T>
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
        /// The XML serializer instance.
        /// </summary>
        protected ISerializer _serializer;

        #endregion

        #region Constructors and Initialization

        /// <summary>
        /// Initializes a new instance of the AbstractXmlStore class with an XML serializer.
        /// </summary>
        /// <param name="serializer">The XML serializer to use. If null, creates a default SystemXmlSerializer.</param>
        protected AbstractXmlStore(ISerializer? serializer = null)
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

        protected sealed override T? ReadCore(Expression<Func<T, bool>>? filter = null)
            => Exclusive(() => ReadCoreLocked(filter));

        /// <inheritdoc />
        protected virtual T? ReadCoreLocked(Expression<Func<T, bool>>? filter = null)
        {
            var found = _items?.Values.Where(x => filter?.Compile()?.Invoke(x) ?? true)?.FirstOrDefault();
            return found == null ? null : Snapshot(found);
        }

        /// <inheritdoc />
        public override T? Read(Guid guid)
        {
            // TASK-812: this overrides the public wrapper, so it opens the gate itself — which refuses an unconfigured
            // store and loads the data before the first read.
            EnsureInitialized();
            return Exclusive(() => _items != null && guid != Guid.Empty && _items.TryGetValue(guid, out var found) ? Snapshot(found) : null);
        }

        protected sealed override Guid CreateCore(T data, StoreDataDelegate<T>? storeDelegate = null)
            => Exclusive(() => CreateCoreLocked(data, storeDelegate));

        /// <inheritdoc />
        protected virtual Guid CreateCoreLocked(T data, StoreDataDelegate<T>? storeDelegate = null)
        {
            EnsureWritable();
            data.EnsureGuid();
            data = StoreDelegates.Apply(storeDelegate, data);
            var stored = Snapshot(data);
            // TASK-625: refused with the shared StoreException (Add threw ArgumentException).
            WriteThrough(new[] { data.Guid!.Value }, () => StoredKeyGuard.AddNew(_items, new[] { stored }));
            return data.Guid.Value;
        }

        protected sealed override void UpdateCore(T data, StoreDataDelegate<T>? storeDelegate = null)
            => Exclusive(() => UpdateCoreLocked(data, storeDelegate));

        /// <inheritdoc />
        protected virtual void UpdateCoreLocked(T data, StoreDataDelegate<T>? storeDelegate = null)
        {
            EnsureWritable();
            // SH-M306 (TASK-555): an update of an entity that is not stored throws instead of writing nothing.
            if (data?.Guid == null || !(_items?.ContainsKey(data.Guid.Value) ?? false))
            {
                throw new EntityNotFoundException(typeof(T), data?.Guid);
            }
            data = StoreDelegates.Apply(storeDelegate, data);
            var stored = Snapshot(data);
            WriteThrough(new[] { data.Guid!.Value }, () =>
            {
                // Checked again in the write's turn: a delete that ran since the check above is not undone by an insert.
                if (!_items.ContainsKey(stored.Guid!.Value)) throw new EntityNotFoundException(typeof(T), stored.Guid);
                _items[stored.Guid!.Value] = stored;
            });
        }

        protected sealed override void DeleteCore(T data)
            => Exclusive(() => DeleteCoreLocked(data));

        /// <inheritdoc />
        protected virtual void DeleteCoreLocked(T data)
        {
            EnsureWritable();
            if (data.Guid != null && (_items?.ContainsKey(data.Guid.Value) ?? false))
            {
                var id = data.Guid.Value;
                WriteThrough(new[] { id }, () => _items.Remove(id));
            }
        }

        #endregion

        #region Query and Count Operations

        protected sealed override long CountCore(Expression<Func<T, bool>>? filter = null)
            => Exclusive(() => CountCoreLocked(filter));

        /// <inheritdoc />
        protected virtual long CountCoreLocked(Expression<Func<T, bool>>? filter = null)
        {
            return _items?.Where(x => filter?.Compile()?.Invoke(x.Value) ?? true)?.Count() ?? 0;
        }

        #endregion

        #region Data Persistence

        /// <summary>
        /// Loads data from the XML file.
        /// </summary>
        protected abstract void LoadData();

        /// <summary>
        /// Saves data to the XML file.
        /// </summary>
        protected abstract void SaveData();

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
        protected void WriteThrough(IEnumerable<Guid> keys, Action change)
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
                SaveData();
                // A successful save rewrote the store's files from the cache, so a file the last load skipped may now hold
                // entities: the baseline is cleared, and a later re-read that cannot read a file falls back to the restore.
                SkippedFiles = new();
            }
            catch
            {
                if (!ReloadAfterFailedWrite(heldBefore, untouched))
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
        /// </summary>
        private readonly object _gate = new();

        private TResult Exclusive<TResult>(Func<TResult> work)
        {
            lock (_gate) return work();
        }

        private void Exclusive(Action work)
        {
            lock (_gate) work();
        }

        /// <summary>
        /// Re-reads the cache from the files after a failed write; false, with the cache as it was, if that fails.
        /// <paramref name="heldBefore"/> is how many entities the cache held before the write's change, and
        /// <paramref name="untouched"/> the ones it held that the write did not touch, which must all read back.
        /// </summary>
        private bool ReloadAfterFailedWrite(int heldBefore, IReadOnlyCollection<Guid> untouched)
        {
            var skippedBefore = SkippedFiles;
            var kept = _items;
            try
            {
                _items = new();
                LoadData();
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

        protected sealed override IEnumerable<T> ReadCore(Expression<Func<T, bool>>? filter = null, OrderBy<T>? orderBy = null, int? limit = null, int? offset = null)
            => Exclusive(() => ReadCoreLocked(filter, orderBy, limit, offset));

        /// <inheritdoc />
        protected virtual IEnumerable<T> ReadCoreLocked(Expression<Func<T, bool>>? filter = null, OrderBy<T>? orderBy = null, int? limit = null, int? offset = null)
        {
            var result = _items?.Values?.Where(x => filter?.Compile()?.Invoke(x) ?? true);

            if (orderBy != null && orderBy.Fields.Count > 0)
            {
                result = OrderByHelper.ApplyTo(result!, orderBy);
            }

            if (offset != null)
            {
                result = result?.Skip(offset.Value);
            }
            if (limit != null)
            {
                result = result?.Take(limit.Value);
            }
            return result?.Select(Snapshot).ToList() ?? Enumerable.Empty<T>();
        }

        protected sealed override void CreateCore(IEnumerable<T> data, StoreDataDelegate<T>? storeDelegate = null)
            => Exclusive(() => CreateCoreLocked(data, storeDelegate));

        /// <inheritdoc />
        protected virtual void CreateCoreLocked(IEnumerable<T> data, StoreDataDelegate<T>? storeDelegate = null)
        {
            EnsureWritable();
            if (data == null) return;

            bool save = false;
            var pending = new List<T>();
            foreach (var itemSource in data.Where(x => x != null))
            {
                var item = itemSource;
                // CR-M098 / CR-L244: a caller-supplied Guid is kept. A stored one is refused below (TASK-567), never
                // upserted.
                item.EnsureGuid();
                item = StoreDelegates.Apply(storeDelegate, item);
                pending.Add(Snapshot(item));
                save = true;
            }
            // TASK-567: a Guid already stored refuses the whole batch; nothing is written.
            if (save)
            {
                WriteThrough(pending.Select(p => p.Guid!.Value), () => StoredKeyGuard.AddNew(_items, pending));
            }
        }

        protected sealed override void UpdateCore(IEnumerable<T> data, StoreDataDelegate<T>? storeDelegate = null)
            => Exclusive(() => UpdateCoreLocked(data, storeDelegate));

        /// <inheritdoc />
        protected virtual void UpdateCoreLocked(IEnumerable<T> data, StoreDataDelegate<T>? storeDelegate = null)
        {
            EnsureWritable();
            // TASK-555: an entity that is not stored is reported, not skipped — the stored ones are still written.
            var missing = new List<Guid>();
            var replacements = new List<T>();
            foreach (var itemSource in data.Where(x => x != null))
            {
                var item = itemSource;
                if (item.Guid == null || !(_items?.ContainsKey(item.Guid.Value) ?? false))
                {
                    missing.Add(item.Guid ?? Guid.Empty);
                    continue;
                }
                item = StoreDelegates.Apply(storeDelegate, item);
                replacements.Add(Snapshot(item));
            }
            if (replacements.Count > 0)
            {
                WriteThrough(replacements.Select(r => r.Guid!.Value), () =>
                {
                    foreach (var r in replacements)
                    {
                        // Checked again in the write's turn: one deleted since the check above is reported, not re-inserted.
                        if (_items.ContainsKey(r.Guid!.Value)) _items[r.Guid!.Value] = r;
                        else missing.Add(r.Guid!.Value);
                    }
                });
            }
            if (missing.Count > 0)
            {
                throw new EntityNotFoundException(typeof(T), missing);
            }
        }

        protected sealed override void DeleteCore(IEnumerable<T> data)
            => Exclusive(() => DeleteCoreLocked(data));

        /// <inheritdoc />
        protected virtual void DeleteCoreLocked(IEnumerable<T> data)
        {
            EnsureWritable();
            var ids = data.Where(x => x != null && x.Guid != null && (_items?.ContainsKey(x.Guid.Value) ?? false))
                .Select(x => x.Guid!.Value).Distinct().ToList();
            if (ids.Count > 0)
            {
                WriteThrough(ids, () =>
                {
                    foreach (var id in ids) _items.Remove(id);
                });
            }
        }

        /// <summary>
        /// TASK-1097's merge gate: reads hand out copies, so the base's filtered update — a read in one turn, a write in
        /// another — let two concurrent increments land as one. Here the read, the action on the copies and the write are
        /// one turn of the store's gate, so a <c>PropertyUpdate</c> increment is not lost.
        /// </summary>
        public override void Update(Expression<Func<T, bool>> filter, Action<T> updateAction)
        {
            RequireFilter(filter, "update", "UpdateAll(updateAction)");
            RequireBoundedFilter(filter, "update", "UpdateAll(updateAction)");
            UpdateInOneTurn(filter, updateAction);
        }

        /// <inheritdoc cref="Update(Expression{Func{T, bool}}, Action{T})"/>
        public override void UpdateAll(Action<T> updateAction) => UpdateInOneTurn(null, updateAction);

        private void UpdateInOneTurn(Expression<Func<T, bool>>? filter, Action<T> updateAction)
        {
            ArgumentNullException.ThrowIfNull(updateAction);
            EnsureInitialized();
            Exclusive(() =>
            {
                var items = ReadCoreLocked(filter, null, null, null).ToList();
                foreach (var item in items) updateAction(item);
                // SH-M434 (TASK-170): a row deleted since the read (a callback re-entering the turn) is skipped, as SQL's
                // UPDATE … WHERE skips it; the rows still stored are written.
                if (items.Count > 0)
                {
                    try { UpdateCoreLocked(items, null); }
                    catch (EntityNotFoundException) { }
                }
            });
        }

        #endregion

        #region Aggregation

        /// <summary>
        /// Executes an aggregation query over the in-memory items using LINQ.
        /// </summary>
        public IReadOnlyList<AggregateResult> Aggregate(AggregateQuery<T> query)
        {
            EnsureInitialized();
            return Exclusive(() => AggregateHelper.LinqAggregate(_items.Values, query));
        }

        #endregion
    }
}
