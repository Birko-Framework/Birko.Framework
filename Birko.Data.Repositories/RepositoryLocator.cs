using System;
using System.Collections.Generic;
using System.Linq;

namespace Birko.Data.Repositories
{
    /// <summary>
    /// Provides a centralized locator for managing repository instances with caching support.
    /// Thread-safe singleton pattern for repository creation and lifecycle management.
    /// </summary>
    public static class RepositoryLocator
    {
        #region Fields

        private static readonly object _lockObject = new();
        private static IDictionary<string, IDictionary<Type, object>>? _repositories;
        // TASK-162: the store each cached repository was built around, where the locator was handed one, so a second
        // call with a DIFFERENT store is refused (SH-M211) and a Destroy evicts every repository on the destroyed
        // store (SH-M212).
        private static readonly Dictionary<object, object> _storeOf = new(ReferenceEqualityComparer.Instance);

        #endregion

        #region Repository Creation

        /// <summary>
        /// Get or create a repository with a specific store instance.
        /// </summary>
        /// <typeparam name="TStore">The type of store.</typeparam>
        /// <typeparam name="TRepository">The type of repository.</typeparam>
        /// <param name="store">The store instance to inject.</param>
        /// <param name="key">Optional key for caching multiple instances with different stores.</param>
        /// <returns>The repository instance.</returns>
        public static TRepository GetRepository<TStore, TRepository>(TStore store, string? key = null)
            where TStore : class, Stores.IBaseStore
            where TRepository : IBaseRepository
        {
            // SH-M210 (TASK-162): keyed by the REPOSITORY type by default, as the factory overload and Destroy<TRepository>()
            // are. Keyed by the store type, a repository created here could never be found by the no-key Destroy.
            var id = key ?? typeof(TRepository).FullName ?? string.Empty;
            var type = typeof(TRepository);
            lock (_lockObject)
            {
                _repositories ??= new Dictionary<string, IDictionary<Type, object>>();
                if (!_repositories.ContainsKey(id))
                {
                    _repositories.Add(id, new Dictionary<Type, object>());
                }

                if (!_repositories[id].ContainsKey(type))
                {
                    var created = (TRepository)Activator.CreateInstance(type, store)!;
                    _repositories[id].Add(type, created);
                    _storeOf[created] = store;
                }
                else if (_storeOf.TryGetValue(_repositories[id][type], out var cachedStore) && !ReferenceEquals(cachedStore, store))
                {
                    // SH-M211 (TASK-162): the store passed was silently ignored on a cache hit, so two differently
                    // configured stores of one type collapsed onto whichever came first.
                    throw new InvalidOperationException(
                        $"{type.Name} is already cached under '{id}' for a different store instance. Pass a key per store.");
                }
                // Read inside the lock (CR-H081): _repositories is a plain Dictionary, so an
                // unlocked read can race a concurrent writer's resize/Remove (undefined behavior).
                return (TRepository)_repositories[id][type];
            }
        }

        /// <summary>
        /// Get or create a repository with a specific store instance using a factory.
        /// </summary>
        /// <typeparam name="TRepository">The type of repository.</typeparam>
        /// <param name="storeFactory">Factory function to create the store.</param>
        /// <param name="key">Optional key for caching multiple instances.</param>
        /// <returns>The repository instance.</returns>
        public static TRepository GetRepository<TRepository>(Func<Stores.IBaseStore> storeFactory, string? key = null)
            where TRepository : IBaseRepository
        {
            var id = key ?? typeof(TRepository).FullName ?? string.Empty;
            var type = typeof(TRepository);
            lock (_lockObject)
            {
                _repositories ??= new Dictionary<string, IDictionary<Type, object>>();
                if (!_repositories.ContainsKey(id))
                {
                    _repositories.Add(id, new Dictionary<Type, object>());
                }

                if (!_repositories[id].ContainsKey(type))
                {
                    var store = storeFactory();
                    var created = (TRepository)Activator.CreateInstance(type, store)!;
                    _repositories[id].Add(type, created);
                    _storeOf[created] = store;
                }
                return (TRepository)_repositories[id][type];
            }
        }

        /// <summary>
        /// Get or create a repository using settings to determine the cache key, constructing it via its
        /// parameterless constructor.
        /// <para>
        /// NOTE: <paramref name="settings"/> is used <b>only</b> as the cache key — it is not applied to the
        /// created repository (this overload has no store/model type with which to build a configured store).
        /// <typeparamref name="TRepository"/> must therefore expose a public parameterless constructor (which
        /// self-provisions its own default store); to apply the settings, use a store-injecting overload such
        /// as <see cref="GetRepository{TStore, TRepository}"/> or call the repository's own SetSettings after
        /// retrieval. A repository whose only constructor takes a store will get a clear exception here.
        /// </para>
        /// </summary>
        /// <typeparam name="TRepository">The type of repository (must have a public parameterless constructor).</typeparam>
        /// <typeparam name="TSettings">The type of settings.</typeparam>
        /// <param name="settings">The settings whose GetId() forms the cache key.</param>
        /// <returns>The repository instance.</returns>
        public static TRepository GetRepository<TRepository, TSettings>(TSettings settings)
            where TRepository : IBaseRepository
            where TSettings : Configuration.ISettings
        {
            var id = settings?.GetId() ?? string.Empty;
            var type = typeof(TRepository);
            lock (_lockObject)
            {
                _repositories ??= new Dictionary<string, IDictionary<Type, object>>();
                if (!_repositories.ContainsKey(id))
                {
                    _repositories.Add(id, new Dictionary<Type, object>());
                }

                if (!_repositories[id].ContainsKey(type))
                {
                    _repositories[id].Add(type, (TRepository)CreateParameterless(type));
                }
                return (TRepository)_repositories[id][type];
            }
        }

        private static object CreateParameterless(Type type)
        {
            try
            {
                return Activator.CreateInstance(type)!;
            }
            catch (MissingMethodException ex)
            {
                throw new InvalidOperationException(
                    $"Repository '{type.FullName}' has no public parameterless constructor. The settings-keyed " +
                    "GetRepository<TRepository, TSettings> overload constructs the repository parameterlessly and " +
                    "uses the settings only as a cache key; use a store-injecting GetRepository overload instead.",
                    ex);
            }
        }

        #endregion

        #region Repository Destruction

        /// <summary>
        /// Destroy a repository created with a specific store.
        /// </summary>
        /// <typeparam name="TRepository">The type of repository.</typeparam>
        /// <param name="key">The key used when creating the repository.</param>
        public static void Destroy<TRepository>(string? key = null)
            where TRepository : IBaseRepository
        {
            // Mutate the shared (non-concurrent) dictionary under the lock (CR-H081); the original
            // Destroy took no lock at all, racing concurrent GetRepository writers. Capture the
            // repository under the lock but call its Destroy() outside, so external code doesn't run
            // while the lock is held (avoids re-entrancy deadlocks).
            TRepository? repository = default;
            lock (_lockObject)
            {
                if (_repositories == null) return;

                var id = key ?? typeof(TRepository).FullName ?? string.Empty;
                if (!_repositories.TryGetValue(id, out var byType)) return;

                var type = typeof(TRepository);
                if (!byType.TryGetValue(type, out var repoObj)) return;

                repository = (TRepository)repoObj;
                byType.Remove(type);
                if (!byType.Any())
                {
                    _repositories.Remove(id);
                }

                // SH-M212 (TASK-162): Destroy() destroys the STORE (for SQL, the table), and every other repository cached
                // on that same store instance would keep pointing at it. They are evicted with it.
                if (_storeOf.Remove(repoObj, out var destroyedStore))
                {
                    foreach (var (otherKey, otherByType) in _repositories.ToList())
                    {
                        foreach (var (otherType, other) in otherByType.ToList())
                        {
                            if (_storeOf.TryGetValue(other, out var s) && ReferenceEquals(s, destroyedStore))
                            {
                                otherByType.Remove(otherType);
                                _storeOf.Remove(other);
                            }
                        }
                        if (!otherByType.Any()) _repositories.Remove(otherKey);
                    }
                }
            }

            repository?.Destroy();
        }

        /// <summary>
        /// Destroy a repository using settings to determine the cache key.
        /// </summary>
        /// <typeparam name="TRepository">The type of repository.</typeparam>
        /// <typeparam name="TSettings">The type of settings.</typeparam>
        /// <param name="settings">The settings used when creating the repository.</param>
        public static void Destroy<TRepository, TSettings>(TSettings settings)
            where TRepository : IBaseRepository
            where TSettings : Configuration.ISettings
        {
            // SH-L199: the key GetRepository<TRepository, TSettings> caches under; a null id fell to the type name instead.
            Destroy<TRepository>(settings?.GetId() ?? string.Empty);
        }

        #endregion
    }
}
