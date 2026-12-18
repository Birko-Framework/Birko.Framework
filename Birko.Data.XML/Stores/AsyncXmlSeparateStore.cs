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
    /// Async XML file-based data store that stores each entity in a separate file.
    /// Files are named using the pattern: {Name}-{Guid}.xml
    /// </summary>
    /// <typeparam name="T">The type of entity, must inherit from <see cref="Models.AbstractModel"/>.</typeparam>
    public class AsyncXmlSeparateStore<T>
        : AsyncXmlStore<T>
        , ISettingsStore<Settings>
        where T : Models.AbstractModel
    {
        #region Fields and Properties

        /// <summary>
        /// Mapping of entity GUIDs to their file paths.
        /// </summary>
        private Dictionary<Guid, string> _files = null!;

        #endregion

        #region Constructors and Initialization

        /// <summary>
        /// Initializes a new instance of the AsyncXmlSeparateStore class.
        /// </summary>
        public AsyncXmlSeparateStore() : base()
        {
            _files = new Dictionary<Guid, string>();
        }

        /// <inheritdoc />
        protected override async Task InitCoreAsync(CancellationToken ct = default)
        {
            // TASK-812: every public operation passes through Init first, so a store that was never configured refuses here (reads too: an empty answer from a store that cannot look is a false one), as the SQL stores do (TASK-170).
            RequireSettings();
            if (!string.IsNullOrEmpty(PathDirectory) && !Directory.Exists(PathDirectory))
            {
                Directory.CreateDirectory(PathDirectory!);
            }
            _files = new Dictionary<Guid, string>();
            // TASK-939: load what is on disk before the first operation, as AsyncXmlStore does. The write overrides here and
            // in AsyncXmlBatchStore work on _items, so a fresh store whose first call was a write saw an empty store: a
            // batch create rewrote batch 0 and deleted every other batch file, and an update or delete missed the entity.
            await EnsureDataLoadedAsync(ct);
        }

        /// <inheritdoc />
        protected override async Task DestroyCoreAsync(CancellationToken ct = default)
        {
            _items?.Clear();
            _loaded = false; // CR-M182: force a reload on the next access after destroy
            _files.Clear();
            if (string.IsNullOrEmpty(PathDirectory) || !Directory.Exists(PathDirectory) || string.IsNullOrEmpty(_settings?.Name))
            {
                return;
            }
            var files = Birko.Helpers.RecordFiles.List(PathDirectory!, _settings.Name + "-*.xml", Birko.Helpers.RecordFiles.IsGuid).ToArray();
            if (files.Any())
            {
                foreach (var file in files)
                {
                    await Task.Run(() => File.Delete(file), ct);
                }
            }
            Birko.Helpers.AtomicFile.DeleteDirectoryIfEmpty(PathDirectory);   // TASK-721: never what else is there
        }

        #endregion

        #region File Management

        /// <summary>
        /// Adds a file mapping for an entity.
        /// </summary>
        /// <param name="guid">The entity GUID.</param>
        /// <param name="name">The file path.</param>
        protected void AddFile(Guid guid, string name)
        {
            _files ??= new Dictionary<Guid, string>();
            _files[guid] = name;
        }

        #endregion

        #region Data Persistence

        /// <inheritdoc />
        protected override async Task LoadDataAsync(CancellationToken ct)
        {
            SkippedFiles = new();   // TASK-1097: this load's, the baseline a re-read is judged by
            if (string.IsNullOrEmpty(PathDirectory) || !Directory.Exists(PathDirectory) || string.IsNullOrEmpty(_settings?.Name))
            {
                _items ??= new();
                return;
            }

            var files = await Task.Run(() => Birko.Helpers.RecordFiles.List(PathDirectory!, _settings.Name + "-*.xml", Birko.Helpers.RecordFiles.IsGuid).ToArray(), ct);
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

                    var item = await ReadFromStreamAsync<T>(fileStream, ct);
                    if (item != null && item.Guid.HasValue)
                    {
                        _items.Add(item.Guid.Value, item);
                        AddFile(item.Guid.Value, file);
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

        /// <inheritdoc />
        protected override async Task SaveDataAsync(CancellationToken ct)
        {
            // Each entity is saved individually in its own file
            // This is handled in CreateCoreAsync, UpdateCoreAsync, and DeleteCoreAsync
            await Task.CompletedTask;
        }

        /// <inheritdoc />
        protected override async Task<Guid> CreateCoreLockedAsync(T data, StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
        {
            EnsureWritable();
            data.EnsureGuid();
            data = StoreDelegates.Apply(storeDelegate, data);
            var stored = Snapshot(data);
            var id = data.Guid!.Value;
            // TASK-1097: the cache keeps a copy, and changes only once the file write has landed; a create claims its key
            // first (a duplicate is refused before anything is written) and gives it back if the write fails.
            // The path is resolved before the key is claimed: a refused path must not leave a key with no file.
            var fileName = $"{RequireSettings().Name}-{id}.xml";
            var filePath = PathValidator.CombineAndValidate(PathDirectory!, fileName);

            // TASK-625: refused with the shared StoreException (Add threw ArgumentException).
            StoredKeyGuard.AddNew(_items, new[] { stored });

            try
            {
                await Task.Run(() =>
                {
                    // File.Create truncates; File.OpenWrite would leave trailing bytes of a stale/longer
                    // file, corrupting the XML (CR-H111).
                    // TASK-721: and atomically, so a failed write leaves no half-written file.
                    Birko.Helpers.AtomicFile.Write(filePath, stream => WriteToStream(stream, stored));
                }, ct);
            }
            catch
            {
                _items.Remove(id);
                throw;
            }
            AddFile(id, filePath);

            return id;
        }

        /// <inheritdoc />
        protected override async Task UpdateCoreLockedAsync(T data, StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
        {
            EnsureWritable();
            // SH-M306 (TASK-555): an update of an entity that is not stored throws instead of writing nothing.
            if (data?.Guid == null || !(_items?.ContainsKey(data.Guid.Value) ?? false))
            {
                throw new EntityNotFoundException(typeof(T), data?.Guid);
            }
            data = StoreDelegates.Apply(storeDelegate, data);
            var stored = Snapshot(data);
            // TASK-1097: the cache keeps a copy, and changes only once the file write has landed; a create claims its key
            // first (a duplicate is refused before anything is written) and gives it back if the write fails.
            if (_files.ContainsKey(stored.Guid!.Value))
            {
                var filePath = _files[stored.Guid.Value];
                await Task.Run(() =>
                {
                    Birko.Helpers.AtomicFile.Write(filePath, stream => WriteToStream(stream, stored));   // TASK-721: was delete-then-write
                }, ct);
            }
            _items[stored.Guid.Value] = stored;
        }

        /// <inheritdoc />
        protected override async Task DeleteCoreLockedAsync(T data, CancellationToken ct = default)
        {
            EnsureWritable();
            if (data.Guid != null && (_items?.ContainsKey(data.Guid.Value) ?? false))
            {
                // TASK-1097: the file goes first; a delete that fails leaves the entity cached and on disk.
                if (_files.ContainsKey(data.Guid.Value))
                {
                    var filePath = _files[data.Guid.Value];
                    await Task.Run(() => File.Delete(filePath), ct);
                    _files.Remove(data.Guid.Value);
                }
                _items.Remove(data.Guid.Value);
            }
        }

        // The bulk *CoreAsync overloads inherited from AbstractAsyncXmlStore only mutate _items and
        // call the no-op SaveDataAsync(), so bulk Create/Update/Delete never wrote files (CR-C22).
        // Route them through the per-file single-item CoreAsync methods so they persist to disk.

        /// <inheritdoc />
        protected override async Task CreateCoreLockedAsync(IEnumerable<T> data, StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
        {
            EnsureWritable();
            foreach (var item in data.Where(x => x != null))
            {
                await CreateCoreLockedAsync(item, storeDelegate, ct);
            }
        }

        /// <inheritdoc />
        protected override async Task UpdateCoreLockedAsync(IEnumerable<T> data, StoreDataDelegate<T>? storeDelegate = null, CancellationToken ct = default)
        {
            EnsureWritable();
            // TASK-555: each item's miss is collected rather than ending the batch — the stored ones are still written.
            var missing = new List<Guid>();
            foreach (var item in data.Where(x => x != null))
            {
                try
                {
                    await UpdateCoreLockedAsync(item, storeDelegate, ct);
                }
                catch (EntityNotFoundException ex)
                {
                    missing.AddRange(ex.Guids);
                }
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
            foreach (var item in data.Where(x => x != null))
            {
                await DeleteCoreLockedAsync(item, ct);
            }
        }

        #endregion
    }
}
