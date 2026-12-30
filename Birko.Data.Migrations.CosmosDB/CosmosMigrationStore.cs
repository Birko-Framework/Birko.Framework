using Microsoft.Azure.Cosmos;
using Microsoft.Azure.Cosmos.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Birko.Data.Migrations.CosmosDB.Settings;

namespace Birko.Data.Migrations.CosmosDB;

/// <summary>
/// Stores migration state in a Cosmos DB container. Container name, state document id,
/// and partition key are configurable via <see cref="CosmosMigrationSettings"/> so multiple
/// modules can share one Cosmos database without colliding on the state document.
/// </summary>
public class CosmosMigrationStore : Data.Migrations.IMigrationStore
{
    private readonly Database _database;
    private readonly CosmosMigrationSettings _settings;
    private Container? _container;
    // CR-L141: a plain init flag, not a data cache. GetAppliedVersions/RecordMigration/RemoveMigration
    // always re-read the state document from Cosmos for correctness under concurrency, so there is no
    // cached state to consult — this only gates EnsureInitialized.
    private bool _initialized;

    /// <summary>
    /// Initializes a new instance of the CosmosMigrationStore class.
    /// </summary>
    public CosmosMigrationStore(Database database, CosmosMigrationSettings? settings = null)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _settings = settings ?? new CosmosMigrationSettings();
    }

    /// <summary>
    /// Initializes the migration store (creates container and state document if needed).
    /// </summary>
    public void Initialize()
    {
        _container = _database.CreateContainerIfNotExistsAsync(
            new ContainerProperties(_settings.MigrationsContainerName, "/partitionKey")
        ).GetAwaiter().GetResult().Container;

        try
        {
            _container.ReadItemAsync<MigrationsStateDocument>(
                _settings.MigrationsDocumentId, new PartitionKey(_settings.MigrationsPartitionKey)
            ).GetAwaiter().GetResult();
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            var initial = new MigrationsStateDocument
            {
                Id = _settings.MigrationsDocumentId,
                PartitionKey = _settings.MigrationsPartitionKey,
                AppliedMigrations = new Dictionary<string, MigrationRecord>()
            };
            _container.CreateItemAsync(initial, new PartitionKey(_settings.MigrationsPartitionKey))
                .GetAwaiter().GetResult();
        }

        _initialized = true;
    }

    /// <summary>
    /// Asynchronously initializes the migration store.
    /// </summary>
    public Task InitializeAsync(CancellationToken cancellationToken = default)
    {
            cancellationToken.ThrowIfCancellationRequested();
        Initialize();
        return Task.CompletedTask;
    }

    /// <summary>
    /// Gets all applied migration versions.
    /// </summary>
    public ISet<long> GetAppliedVersions()
    {
        EnsureInitialized();

        try
        {
            var response = _container!.ReadItemAsync<MigrationsStateDocument>(
                _settings.MigrationsDocumentId, new PartitionKey(_settings.MigrationsPartitionKey)
            ).GetAwaiter().GetResult();

            var state = response.Resource;
            if (state?.AppliedMigrations == null)
            {
                return new HashSet<long>();
            }

            return new HashSet<long>(state.AppliedMigrations.Values.Select(m => m.Version));
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return new HashSet<long>();
        }
    }

    /// <summary>
    /// Asynchronously gets all applied migration versions.
    /// </summary>
    public Task<ISet<long>> GetAppliedVersionsAsync(CancellationToken cancellationToken = default)
    {
            cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(GetAppliedVersions());
    }

    /// <summary>
    /// Records that a migration has been applied.
    /// </summary>
    public void RecordMigration(Data.Migrations.IMigration migration)
    {
        EnsureInitialized();
        UpdateState(state =>
        {
            state.AppliedMigrations ??= new Dictionary<string, MigrationRecord>();
            state.AppliedMigrations[migration.Version.ToString()] = new MigrationRecord
            {
                Version = migration.Version,
                Name = migration.Name,
                Description = migration.Description,
                CreatedAt = migration.CreatedAt,
                AppliedAt = DateTime.UtcNow
            };
            return true;
        });
    }

    /// <summary>
    /// Reads the state document, applies <paramref name="change"/>, and replaces it only if nobody wrote it in between,
    /// re-reading on a conflict.
    /// </summary>
    /// <remarks>
    /// SH-M186 (TASK-152): the replace carried no ETag, so two processes recording different versions at startup each
    /// wrote back the document they had read, and one version was lost: that migration ran again on the next Migrate.
    /// </remarks>
    private void UpdateState(Func<MigrationsStateDocument, bool> change)
    {
        for (var attempt = 1; ; attempt++)
        {
            var response = _container!.ReadItemAsync<MigrationsStateDocument>(
                _settings.MigrationsDocumentId, new PartitionKey(_settings.MigrationsPartitionKey)
            ).GetAwaiter().GetResult();

            // TASK-178, SH-L181: a state item that reads back as null is refused by name; RecordMigration dereferenced it.
            var state = response.Resource ?? throw new InvalidOperationException(
                $"The migrations state document '{_settings.MigrationsDocumentId}' read back empty, so it cannot be updated.");
            if (!change(state)) return;

            try
            {
                _container.ReplaceItemAsync(response.Resource, _settings.MigrationsDocumentId, new PartitionKey(_settings.MigrationsPartitionKey),
                    new ItemRequestOptions { IfMatchEtag = response.ETag }).GetAwaiter().GetResult();
                return;
            }
            catch (CosmosException ex) when (ex.StatusCode == System.Net.HttpStatusCode.PreconditionFailed && attempt < 50)
            {
                // Another writer got there first: read its document and apply the change to that, after a jittered
                // pause so contending writers stop colliding in lockstep.
                System.Threading.Thread.Sleep(System.Random.Shared.Next(1, 10 * Math.Min(attempt, 10)));
            }
        }
    }

    /// <summary>
    /// Asynchronously records that a migration has been applied.
    /// </summary>
    public Task RecordMigrationAsync(Data.Migrations.IMigration migration, CancellationToken cancellationToken = default)
    {
            cancellationToken.ThrowIfCancellationRequested();
        RecordMigration(migration);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Removes a migration record (when downgrading).
    /// </summary>
    public void RemoveMigration(Data.Migrations.IMigration migration)
    {
        EnsureInitialized();
        UpdateState(state => state?.AppliedMigrations?.Remove(migration.Version.ToString()) == true);
    }

    /// <summary>
    /// Asynchronously removes a migration record.
    /// </summary>
    public Task RemoveMigrationAsync(Data.Migrations.IMigration migration, CancellationToken cancellationToken = default)
    {
            cancellationToken.ThrowIfCancellationRequested();
        RemoveMigration(migration);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Gets the current version of the database.
    /// </summary>
    public long GetCurrentVersion()
    {
        var versions = GetAppliedVersions();
        return versions.Any() ? versions.Max() : 0;
    }

    /// <summary>
    /// Asynchronously gets the current version.
    /// </summary>
    public Task<long> GetCurrentVersionAsync(CancellationToken cancellationToken = default)
    {
            cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(GetCurrentVersion());
    }

    private void EnsureInitialized()
    {
        if (!_initialized)
        {
            Initialize();
        }
    }

    /// <summary>
    /// Internal document class for storing migration state.
    /// </summary>
    internal class MigrationsStateDocument
    {
        public string Id { get; set; } = string.Empty;
        public string PartitionKey { get; set; } = string.Empty;
        public Dictionary<string, MigrationRecord> AppliedMigrations { get; set; } = new();
    }

    internal class MigrationRecord
    {
        public long Version { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public DateTime AppliedAt { get; set; }
    }
}
