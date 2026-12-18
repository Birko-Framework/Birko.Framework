using System;
using Birko.Data.Exceptions;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Birko.Helpers;

using Birko.Data.Stores;
using Birko.Configuration;

namespace Birko.Data.XML.Stores
{
    /// <summary>
    /// XML file-based data store that stores each entity in a separate file.
    /// Files are named using the pattern: {Name}-{Guid}.xml
    /// </summary>
    /// <typeparam name="T">The type of entity, must inherit from <see cref="Models.AbstractModel"/>.</typeparam>
    public class XmlSeparateStore<T>
        : XmlStore<T>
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
        /// Initializes a new instance of the XmlSeparateStore class.
        /// </summary>
        public XmlSeparateStore() : base()
        {
            _files = new Dictionary<Guid, string>();
        }

        /// <inheritdoc />
        protected override void InitCore()
        {
            // TASK-812: every public operation passes through Init first, so a store that was never configured refuses here (reads too: an empty answer from a store that cannot look is a false one), as the SQL stores do (TASK-170).
            RequireSettings();
            if (!string.IsNullOrEmpty(PathDirectory) && !Directory.Exists(PathDirectory))
            {
                Directory.CreateDirectory(PathDirectory!);
            }
            _files = new Dictionary<Guid, string>();
        }

        /// <inheritdoc />
        protected override void DestroyCore()
        {
            _items?.Clear();
            _files.Clear();
            if (string.IsNullOrEmpty(PathDirectory) || !Directory.Exists(PathDirectory) || string.IsNullOrEmpty(_settings.Name))
            {
                return;
            }
            var files = Birko.Helpers.RecordFiles.List(PathDirectory!, _settings.Name + "-*.xml", Birko.Helpers.RecordFiles.IsGuid).ToArray();
            if (files.Any())
            {
                foreach (var file in files)
                {
                    File.Delete(file);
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
        protected override void LoadData()
        {
            SkippedFiles = new();   // TASK-1097: this load's, the baseline a re-read is judged by
            if (string.IsNullOrEmpty(PathDirectory) || !Directory.Exists(PathDirectory) || string.IsNullOrEmpty(_settings.Name))
            {
                _items ??= new();
                return;
            }

            var files = Birko.Helpers.RecordFiles.List(PathDirectory!, _settings.Name + "-*.xml", Birko.Helpers.RecordFiles.IsGuid).ToArray();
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
                    using FileStream fileStream = File.OpenRead(file);
                    var item = ReadFromStream<T>(fileStream);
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
        protected override void SaveData()
        {
            // Each entity is saved individually in its own file
            // This is handled in CreateCore, UpdateCore, and DeleteCore
        }

        /// <inheritdoc />
        protected override Guid CreateCoreLocked(T data, StoreDataDelegate<T>? storeDelegate = null)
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

            // Use File.Create (truncating): File.OpenWrite opens at offset 0 WITHOUT truncating, so a
            // shorter payload over a stale/longer {Name}-{Guid}.xml (crash re-create / reused Guid)
            // left trailing bytes → malformed XML silently skipped on load (CR-H111).
            // TASK-721: and atomically, so a failed write leaves no half-written file the loader would skip.
            try
            {
                Birko.Helpers.AtomicFile.Write(filePath, stream => WriteToStream(stream, stored));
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
        protected override void UpdateCoreLocked(T data, StoreDataDelegate<T>? storeDelegate = null)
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
                Birko.Helpers.AtomicFile.Write(filePath, stream => WriteToStream(stream, stored));   // TASK-721: was delete-then-write
            }
            _items[stored.Guid.Value] = stored;
        }

        /// <inheritdoc />
        protected override void DeleteCoreLocked(T data)
        {
            EnsureWritable();
            if (data.Guid != null && (_items?.ContainsKey(data.Guid.Value) ?? false))
            {
                // TASK-1097: the file goes first; a delete that fails leaves the entity cached and on disk.
                if (_files.ContainsKey(data.Guid.Value))
                {
                    var filePath = _files[data.Guid.Value];
                    File.Delete(filePath);
                    _files.Remove(data.Guid.Value);
                }
                _items.Remove(data.Guid.Value);
            }
        }

        // The bulk Core overloads inherited from AbstractXmlStore only mutate _items and call the
        // no-op SaveData(), so bulk Create/Update/Delete never wrote files (CR-C22). Route them
        // through the per-file single-item Core methods so bulk operations persist to disk.

        /// <inheritdoc />
        protected override void CreateCoreLocked(IEnumerable<T> data, StoreDataDelegate<T>? storeDelegate = null)
        {
            EnsureWritable();
            foreach (var item in data.Where(x => x != null))
            {
                CreateCoreLocked(item, storeDelegate);
            }
        }

        /// <inheritdoc />
        protected override void UpdateCoreLocked(IEnumerable<T> data, StoreDataDelegate<T>? storeDelegate = null)
        {
            EnsureWritable();
            // TASK-555: each item's miss is collected rather than ending the batch — the stored ones are still written.
            var missing = new List<Guid>();
            foreach (var item in data.Where(x => x != null))
            {
                try
                {
                    UpdateCoreLocked(item, storeDelegate);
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
        protected override void DeleteCoreLocked(IEnumerable<T> data)
        {
            EnsureWritable();
            foreach (var item in data.Where(x => x != null))
            {
                DeleteCoreLocked(item);
            }
        }

        #endregion
    }
}
