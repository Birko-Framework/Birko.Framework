using System;
using Birko.Data.Exceptions;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Birko.Helpers;

using Birko.Data.Stores;
using Birko.Configuration;

namespace Birko.Data.XML.Stores
{
    /// <summary>
    /// Async XML file-based data store that stores entities in batched files.
    /// Entities are grouped into batch files based on the configured batch size.
    /// </summary>
    /// <typeparam name="T">The type of entity, must inherit from <see cref="Models.AbstractModel"/>.</typeparam>
    public class AsyncXmlBatchStore<T>
        : AsyncXmlSeparateStore<T>
        , ISettingsStore<Settings>
        , ISettingsStore<ISettings>
        where T : Models.AbstractModel
    {
        #region Fields and Properties

        /// <summary>
        /// The maximum number of entities per batch file.
        /// </summary>
        private int _batchSize = 1024;

        #endregion

        #region Constructors and Initialization

        /// <summary>
        /// Initializes a new instance of the AsyncXmlBatchStore class.
        /// </summary>
        public AsyncXmlBatchStore() : base()
        {
        }

        /// <summary>
        /// Sets the batch settings for the store.
        /// </summary>
        /// <param name="settings">The batch settings to apply.</param>
        /// <exception cref="InvalidDataException">Thrown when settings is not a BatchSettings instance.</exception>
        public override void SetSettings(Settings settings)
        {
            if (settings is not BatchSettings batchSettings)
            {
                throw new InvalidDataException(nameof(settings));
            }
            _batchSize = batchSettings.BatchSize;
            base.SetSettings(settings);
        }

        // NOTE: intentionally NOT redeclaring SetSettings(ISettings) with `new` — see XmlBatchStore
        // for why (it hid the SetSettings(Settings) override from member lookup and recursed forever).
        // The inherited AsyncXmlStore.SetSettings(ISettings) satisfies ISettingsStore<ISettings>.

        #endregion

        #region Data Persistence

        /// <summary>
        /// Persists all items as batched List&lt;T&gt; files named {Name}-{index}.xml, matching
        /// LoadDataAsync's ReadFromStreamAsync&lt;List&lt;T&gt;&gt;. The inherited AsyncXmlSeparateStore
        /// wrote a single entity per file, so batch round-trips lost all data (CR-C21).
        /// </summary>
        protected override async Task SaveDataAsync(CancellationToken ct)
        {
            if (string.IsNullOrEmpty(PathDirectory) || string.IsNullOrEmpty(_settings?.Name))
            {
                return;
            }
            if (!Directory.Exists(PathDirectory))
            {
                Directory.CreateDirectory(PathDirectory!);
            }

            // TASK-721: each batch is written atomically and the batches no longer needed are deleted afterwards; the
            // stale files used to be deleted first, so a failed write lost every batch.
            var stale = Birko.Helpers.RecordFiles.List(PathDirectory!, _settings.Name + "-*.xml", Birko.Helpers.RecordFiles.IsIndex).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var all = _items.Values.ToList();
            var size = _batchSize > 0 ? _batchSize : 1024;
            for (int offset = 0, batchIndex = 0; offset < all.Count; offset += size, batchIndex++)
            {
                var chunk = all.Skip(offset).Take(size).ToList();
                var fileName = $"{_settings.Name}-{batchIndex}.xml";
                var filePath = PathValidator.CombineAndValidate(PathDirectory!, fileName);
                await Birko.Helpers.AtomicFile.WriteAsync(filePath, stream => WriteToStreamAsync(stream, chunk, ct), ct);
                stale.Remove(filePath);
            }
            foreach (var file in stale)
            {
                File.Delete(file);
            }
        }

        // Batch files hold List<T>, so the per-entity single-item writes inherited from
        // AsyncXmlSeparateStore don't apply. Mutate _items and rewrite the batch files via
        // SaveDataAsync for every CRUD path (single + bulk).

        /// <inheritdoc />
        protected override async Task<Guid> CreateCoreLockedAsync(T data, StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
        {
            EnsureWritable();
            data.EnsureGuid();
            data = StoreDelegates.Apply(storeDelegate, data);
            // TASK-567: create never overwrites a stored entity.
            // TASK-1097: the cache keeps a copy, put back if the write fails.
            var stored = Snapshot(data);
            await WriteThroughAsync(new[] { data.Guid!.Value }, () => StoredKeyGuard.AddNew(_items, new[] { stored }), ct);
            return data.Guid.Value;
        }

        /// <inheritdoc />
        protected override async Task UpdateCoreLockedAsync(T data, StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
        {
            EnsureWritable();
            // SH-M306 (TASK-555): an update of an entity that is not stored throws instead of writing nothing.
            if (data?.Guid == null || !_items.ContainsKey(data.Guid.Value))
            {
                throw new EntityNotFoundException(typeof(T), data?.Guid);
            }
            data = StoreDelegates.Apply(storeDelegate, data);
            var stored = Snapshot(data);
            await WriteThroughAsync(new[] { stored.Guid!.Value }, () =>
            {
                // Checked again in the write's turn: a delete that ran since the check above is not undone by an insert.
                if (!_items.ContainsKey(stored.Guid!.Value)) throw new EntityNotFoundException(typeof(T), stored.Guid);
                _items[stored.Guid!.Value] = stored;
            }, ct);
        }

        /// <inheritdoc />
        protected override async Task DeleteCoreLockedAsync(T data, CancellationToken ct = default)
        {
            EnsureWritable();
            if (data.Guid != null && _items.ContainsKey(data.Guid.Value))
            {
                var id = data.Guid.Value;
                await WriteThroughAsync(new[] { id }, () => _items.Remove(id), ct);
            }
        }

        /// <inheritdoc />
        protected override async Task CreateCoreLockedAsync(IEnumerable<T> data, StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
        {
            EnsureWritable();
            var changed = false;
            var pending = new List<T>();
            foreach (var itemSource in data.Where(x => x != null))
            {
                var item = itemSource;
                item.EnsureGuid();
                item = StoreDelegates.Apply(storeDelegate, item);
                pending.Add(Snapshot(item));
                changed = true;
            }
            // TASK-567: a Guid already stored refuses the whole batch; nothing is written.
            if (changed) await WriteThroughAsync(pending.Select(p => p.Guid!.Value), () => StoredKeyGuard.AddNew(_items, pending), ct);
        }

        /// <inheritdoc />
        protected override async Task UpdateCoreLockedAsync(IEnumerable<T> data, StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
        {
            EnsureWritable();
            // TASK-555: an entity that is not stored is reported, not skipped — the stored ones are still written.
            var missing = new List<Guid>();
            var replacements = new List<T>();
            var changed = false;
            foreach (var itemSource in data.Where(x => x != null))
            {
                var item = itemSource;
                if (item.Guid == null || !_items.ContainsKey(item.Guid.Value))
                {
                    missing.Add(item.Guid ?? Guid.Empty);
                    continue;
                }
                item = StoreDelegates.Apply(storeDelegate, item);
                replacements.Add(Snapshot(item));
                changed = true;
            }
            if (changed)
            {
                await WriteThroughAsync(replacements.Select(r => r.Guid!.Value), () =>
                {
                    foreach (var r in replacements)
                    {
                        // Checked again in the write's turn: one deleted since the check above is reported, not re-inserted.
                        if (_items.ContainsKey(r.Guid!.Value)) _items[r.Guid!.Value] = r;
                        else missing.Add(r.Guid!.Value);
                    }
                }, ct);
            }
            if (missing.Count > 0)
            {
                throw new EntityNotFoundException(typeof(T), missing);
            }
        }

        /// <inheritdoc />
        protected override async Task DeleteCoreLockedAsync(IEnumerable<T> data, CancellationToken ct = default)
        {
            EnsureWritable();
            var ids = new List<Guid>();
            var changed = false;
            foreach (var item in data.Where(x => x != null))
            {
                if (item.Guid != null && _items.ContainsKey(item.Guid.Value))
                {
                    ids.Add(item.Guid.Value);
                    changed = true;
                }
            }
            if (changed)
            {
                await WriteThroughAsync(ids, () =>
                {
                    foreach (var id in ids) _items.Remove(id);
                }, ct);
            }
        }

        /// <inheritdoc />
        protected override async Task LoadDataAsync(CancellationToken ct)
        {
            SkippedFiles = new();   // TASK-1097: this load's, the baseline a re-read is judged by
            if (string.IsNullOrEmpty(PathDirectory) || !Directory.Exists(PathDirectory) || string.IsNullOrEmpty(_settings?.Name))
            {
                _items ??= new();
                return;
            }
            // TASK-931: in batch order, so the next save writes every entity back into the file it came from.
            var files = await Task.Run(() => Birko.Helpers.RecordFiles.ListByIndex(PathDirectory!, _settings.Name + "-*.xml"), ct);
            if (!files.Any())
            {
                _items = new();
                return;
            }

            _items = new();
            foreach (var file in files)
            {
                try
                {
                    using FileStream fileStream = new FileStream(
                        file,
                        FileMode.Open,
                        FileAccess.Read,
                        FileShare.Read,
                        bufferSize: 4096,
                        useAsync: true);

                    var items = await ReadFromStreamAsync<List<T>>(fileStream, ct);
                    if (items != null)
                    {
                        foreach (var item in items)
                        {
                            if (item?.Guid.HasValue == true)   // TASK-721: a null record is skipped
                            {
                                _items.Add(item.Guid.Value, item);
                            }
                        }
                    }
                }
                catch
                {
                    // Skip files that cannot be read (counted: TASK-1097's re-read after a failed write refuses a partial load)
                    SkippedFiles.Add(file);
                    continue;
                }
            }
        }

        #endregion
    }
}
