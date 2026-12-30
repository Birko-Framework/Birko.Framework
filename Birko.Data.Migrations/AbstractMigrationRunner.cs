using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Birko.Data.Migrations
{
    /// <summary>
    /// Abstract base class for migration runners.
    /// Handles the logic of determining which migrations to run.
    /// </summary>
    public abstract class AbstractMigrationRunner : IMigrationRunner
    {
        private readonly List<IMigration> _migrations = new();
        // TASK-178, SH-L178: read across threads, and set under the gate so two concurrent initializations run the store's
        // once; it was a plain flag tested and set outside any lock.
        private volatile bool _isInitialized;
        private readonly SemaphoreSlim _initGate = new(1, 1);

        /// <summary>
        /// Gets the migration store used to track state.
        /// </summary>
        public IMigrationStore Store { get; }

        /// <summary>
        /// Gets all registered migrations.
        /// </summary>
        public IReadOnlyList<IMigration> Migrations => _migrations;

        /// <summary>
        /// Gets the current database version.
        /// </summary>
        public long CurrentVersion => Store.GetCurrentVersion();

        /// <summary>
        /// Gets the latest available migration version.
        /// </summary>
        public long LatestVersion => _migrations.Any() ? _migrations.Max(m => m.Version) : 0;

        /// <summary>
        /// Initializes a new instance of the AbstractMigrationRunner class.
        /// </summary>
        /// <param name="store">The migration store to use.</param>
        protected AbstractMigrationRunner(IMigrationStore store)
        {
            Store = store ?? throw new ArgumentNullException(nameof(store));
        }

        /// <summary>
        /// Registers migrations for execution.
        /// </summary>
        public void RegisterMigrations(params IMigration[] migrations)
        {
            if (migrations == null) return;

            // TASK-178, SH-L179: the whole batch is checked before any of it is added, so a refused batch leaves the
            // registrations as they were (and sorted). It added the migrations before the duplicate, then threw past the sort.
            var batch = migrations.Where(m => m != null).ToList();
            foreach (var migration in batch)
            {
                if (_migrations.Any(m => m.Version == migration.Version) || batch.Count(m => m.Version == migration.Version) > 1)
                {
                    throw new InvalidOperationException($"A migration with version {migration.Version} is already registered.");
                }
            }
            _migrations.AddRange(batch);

            // Sort by version
            _migrations.Sort((a, b) => a.Version.CompareTo(b.Version));
        }

        /// <summary>
        /// Registers migrations from an enumeration.
        /// </summary>
        public void RegisterMigrations(IEnumerable<IMigration> migrations)
        {
            if (migrations != null)
            {
                RegisterMigrations(migrations.ToArray());
            }
        }

        /// <summary>
        /// Initializes the migration runner and store.
        /// </summary>
        public void Initialize()
        {
            if (_isInitialized) return;
            _initGate.Wait();
            try
            {
                if (_isInitialized) return;
                Store.Initialize();
                _isInitialized = true;
            }
            finally
            {
                _initGate.Release();
            }
        }

        /// <summary>
        /// Runs one migration's <see cref="IMigration.Up"/> or <see cref="IMigration.Down"/> against
        /// <paramref name="context"/>, then fails it if it left a schema chain unfinished. Every runner calls this, before
        /// it records the migration.
        /// </summary>
        /// <remarks>
        /// TASK-627 (SH-M245): a <c>CreateIndex(...).WithField(...)</c> without <c>Build()</c> emitted nothing and the
        /// migration was recorded as applied, a schema change missed for good with no error. The omission compiles, so it
        /// is caught here, when the migration ends, from <see cref="Patterns.Schema.ISchemaBuilder.PendingBuilds"/>.
        /// </remarks>
        /// <exception cref="Exceptions.MigrationException">A chain was never finished; the message names each.</exception>
        protected static void ApplyMigration(IMigration migration, MigrationDirection direction, Context.IMigrationContext context)
        {
            if (direction == MigrationDirection.Up)
                migration.Up(context);
            else
                migration.Down(context);

            var pending = context.Schema?.PendingBuilds;
            if (pending == null || pending.Count == 0)
            {
                return;
            }

            throw new Exceptions.MigrationException(migration, direction,
                $"Migration {migration.Version} ({migration.Name}) {direction} never called Build() on "
                + string.Join(", ", pending)
                + ", so it was not applied (the builder emits nothing until Build()). The migration is not recorded.");
        }

        /// <summary>
        /// The exception a runner throws when a run fails, blaming the migration that was executing.
        /// </summary>
        /// <remarks>
        /// SH-M172 (TASK-152): runners blamed <c>migrations[executed.Count]</c>, which is past the end when the failure
        /// comes after every migration ran (a transaction's <c>Commit</c>), so an ArgumentOutOfRangeException thrown
        /// inside the catch replaced the real failure. MongoMigrationRunner guarded it (CR-H063); the others did not.
        /// </remarks>
        protected static Exceptions.MigrationException RunFailed(
            IReadOnlyList<IMigration> migrations, int executedCount, MigrationDirection direction, string message, Exception inner)
            => executedCount < migrations.Count
                ? new Exceptions.MigrationException(migrations[executedCount], direction, message, inner)
                : new Exceptions.MigrationException(
                    $"{message} Every migration ran; the failure came after them ({inner.GetType().Name}: {inner.Message}).", inner);

        /// <summary>
        /// Asynchronously initializes the migration runner and store.
        /// </summary>
        public virtual async Task InitializeAsync(CancellationToken cancellationToken = default)
        {
            if (_isInitialized) return;
            await _initGate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                if (_isInitialized) return;
                // Use the store's real async init instead of blocking on the sync path (CR-H054).
                await Store.InitializeAsync(cancellationToken).ConfigureAwait(false);
                _isInitialized = true;
            }
            finally
            {
                _initGate.Release();
            }
        }

        /// <summary>
        /// Migrates up to the specified version.
        /// If target is null, migrates to the latest version.
        /// </summary>
        public virtual MigrationResult Migrate(long? targetVersion = null)
        {
            EnsureInitialized();

            var current = CurrentVersion;
            var target = targetVersion ?? LatestVersion;

            if (target < current)
            {
                return MigrationResult.Failed(current, MigrationDirection.Up, $"Target version {target} is less than current version {current}. Use Rollback for downgrades.");
            }

            // Nothing to run is decided by the selection, not by target == current: a back-dated pending migration
            // sits below the current version (SH-M182).
            if (GetMigrationsToExecute(current, target, MigrationDirection.Up).Count == 0)
            {
                return MigrationResult.Successful(current, target, MigrationDirection.Up, Array.Empty<ExecutedMigration>());
            }

            return ExecuteMigrations(current, target, MigrationDirection.Up);
        }

        /// <summary>
        /// Asynchronously migrates up to the specified version.
        /// </summary>
        public virtual async Task<MigrationResult> MigrateAsync(long? targetVersion = null, CancellationToken cancellationToken = default)
        {
            EnsureInitialized();

            // Await the store's async version query + async execution instead of blocking (CR-H054).
            var current = await Store.GetCurrentVersionAsync(cancellationToken).ConfigureAwait(false);
            var target = targetVersion ?? LatestVersion;

            if (target < current)
            {
                return MigrationResult.Failed(current, MigrationDirection.Up, $"Target version {target} is less than current version {current}. Use Rollback for downgrades.");
            }

            // See Migrate (SH-M182).
            if (GetMigrationsToExecute(current, target, MigrationDirection.Up).Count == 0)
            {
                return MigrationResult.Successful(current, target, MigrationDirection.Up, Array.Empty<ExecutedMigration>());
            }

            return await ExecuteMigrationsAsync(current, target, MigrationDirection.Up, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Rolls back to the specified version.
        /// </summary>
        public virtual MigrationResult Rollback(long targetVersion)
        {
            EnsureInitialized();

            var current = CurrentVersion;

            if (targetVersion == current)
            {
                return MigrationResult.Successful(current, current, MigrationDirection.Down, Array.Empty<ExecutedMigration>());
            }

            if (targetVersion > current)
            {
                return MigrationResult.Failed(current, MigrationDirection.Down, $"Target version {targetVersion} is greater than current version {current}. Use Migrate for upgrades.");
            }

            return ExecuteMigrations(current, targetVersion, MigrationDirection.Down);
        }

        /// <summary>
        /// Asynchronously rolls back to the specified version.
        /// </summary>
        public virtual async Task<MigrationResult> RollbackAsync(long targetVersion, CancellationToken cancellationToken = default)
        {
            EnsureInitialized();

            var current = await Store.GetCurrentVersionAsync(cancellationToken).ConfigureAwait(false);

            if (targetVersion == current)
            {
                return MigrationResult.Successful(current, current, MigrationDirection.Down, Array.Empty<ExecutedMigration>());
            }

            if (targetVersion > current)
            {
                return MigrationResult.Failed(current, MigrationDirection.Down, $"Target version {targetVersion} is greater than current version {current}. Use Migrate for upgrades.");
            }

            return await ExecuteMigrationsAsync(current, targetVersion, MigrationDirection.Down, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Gets pending migrations (not yet applied).
        /// </summary>
        public IReadOnlyList<IMigration> GetPendingMigrations()
        {
            EnsureInitialized();
            var applied = Store.GetAppliedVersions();
            return _migrations.Where(m => !applied.Contains(m.Version)).ToList();
        }

        /// <summary>
        /// Gets applied migrations that could be rolled back.
        /// </summary>
        public IReadOnlyList<IMigration> GetAppliedMigrations()
        {
            EnsureInitialized();
            var applied = Store.GetAppliedVersions();
            return _migrations.Where(m => applied.Contains(m.Version)).ToList();
        }

        /// <summary>
        /// Executes migrations in the specified direction.
        /// Derived classes should override this to handle transactions.
        /// </summary>
        protected abstract MigrationResult ExecuteMigrations(long fromVersion, long toVersion, MigrationDirection direction);

        /// <summary>
        /// Async execution hook used by MigrateAsync/RollbackAsync. The default delegates to the
        /// synchronous <see cref="ExecuteMigrations"/>; providers that perform network/DB I/O should
        /// override this to await their real async path rather than block a thread (CR-H054).
        /// </summary>
        protected virtual Task<MigrationResult> ExecuteMigrationsAsync(long fromVersion, long toVersion, MigrationDirection direction, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(ExecuteMigrations(fromVersion, toVersion, direction));
        }

        /// <summary>
        /// Gets the migrations to execute for a version range.
        /// </summary>
        protected IReadOnlyList<IMigration> GetMigrationsToExecute(long fromVersion, long toVersion, MigrationDirection direction)
        {
            // SH-M182 / SH-M183 (TASK-152): selected from the APPLIED SET, as GetPendingMigrations is. By version range
            // alone, a migration added with a version below the current one (a merged branch) was listed as pending
            // and never run, because current = MAX(applied); and a rollback ran Down for every registered version in
            // the range, including ones never applied, undoing changes their Up never made.
            var applied = Store.GetAppliedVersions();
            IEnumerable<IMigration> query = direction == MigrationDirection.Up
                ? _migrations.Where(m => !applied.Contains(m.Version) && m.Version <= toVersion)
                : _migrations.Where(m => applied.Contains(m.Version) && m.Version <= fromVersion && m.Version > toVersion);

            // Reverse order for Down migrations
            return direction == MigrationDirection.Up
                ? query.OrderBy(m => m.Version).ToList()
                : query.OrderByDescending(m => m.Version).ToList();
        }

        private void EnsureInitialized()
        {
            if (!_isInitialized)
            {
                throw new InvalidOperationException("Migration runner has not been initialized. Call Initialize() first.");
            }
        }
    }
}
