using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Birko.Data.Migrations.MongoDB
{
    /// <summary>
    /// Executes MongoDB migrations.
    /// </summary>
    public class MongoMigrationRunner : Data.Migrations.AbstractMigrationRunner
    {
        private readonly IMongoClient _client;
        private readonly IMongoDatabase _database;
        private readonly Settings.MongoMigrationSettings _settings;

        /// <summary>
        /// Gets the MongoDB client.
        /// </summary>
        public IMongoClient Client => _client;

        /// <summary>
        /// Gets the MongoDB database.
        /// </summary>
        public IMongoDatabase Database => _database;

        /// <summary>
        /// Initializes a new instance of the MongoMigrationRunner class.
        /// </summary>
        /// <param name="mongoClient">MongoDB client wrapper from the store. Use <c>store.Client</c> to pass it.</param>
        /// <param name="settings">Migration settings.</param>
        public MongoMigrationRunner(global::Birko.Data.MongoDB.MongoDBClient mongoClient, Settings.MongoMigrationSettings? settings = null)
            // TASK-722: checked before the base call reads it; a null client was a NullReferenceException (measured).
            : base(new MongoMigrationStore((mongoClient ?? throw new ArgumentNullException(nameof(mongoClient))).Database, settings))
        {
            // TASK-178, SH-L185: named for what is missing; both blamed the client itself.
            _client = mongoClient.Client ?? throw new ArgumentException("The MongoDBClient has no Client.", nameof(mongoClient));
            _database = mongoClient.Database ?? throw new ArgumentException("The MongoDBClient has no Database.", nameof(mongoClient));
            _settings = settings ?? new Settings.MongoMigrationSettings();
        }

        /// <summary>
        /// Executes migrations in the specified direction.
        /// </summary>
        protected override Data.Migrations.MigrationResult ExecuteMigrations(long fromVersion, long toVersion, Data.Migrations.MigrationDirection direction)
        {
            var migrations = GetMigrationsToExecute(fromVersion, toVersion, direction);
            var executed = new List<Data.Migrations.ExecutedMigration>();

            if (!migrations.Any())
            {
                return Data.Migrations.MigrationResult.Successful(fromVersion, toVersion, direction, executed);
            }

            var store = (MongoMigrationStore)Store;

            // Use session if enabled and available (requires replica set)
            IClientSessionHandle? session = null;
            try
            {
                // TASK-178, SH-L186: a sharded cluster runs multi-document transactions too (MongoDB 4.2+); it ran sessionless.
                if (_settings.UseSession && _client.Cluster.Description.Type is ClusterType.ReplicaSet or ClusterType.Sharded)
                {
                    session = _client.StartSession();
                    session.StartTransaction();
                }

                // SH-H031: the store's bookkeeping writes have to join the same transaction as the
                // migration bodies. Without this they were sessionless and committed immediately, so an
                // AbortTransaction below rolled back the DATA and left the version rows behind -- marking
                // migrations permanently applied with their changes gone. Scoped so the store cannot be
                // left holding a committed session.
                using var storeSession = store.EnterSession(session);

                foreach (var migration in migrations)
                {
                    // Thread the session so the migration's operations join the transaction (CR-C09).
                    var context = new Context.MongoMigrationContext(_database, session);
                    ApplyMigration(migration, direction, context);

                    // Update store record
                    if (direction == Data.Migrations.MigrationDirection.Up)
                    {
                        store.RecordMigration(migration);
                    }
                    else
                    {
                        store.RemoveMigration(migration);
                    }

                    executed.Add(new Data.Migrations.ExecutedMigration(migration, direction));
                }

                session?.CommitTransaction();

                return Data.Migrations.MigrationResult.Successful(fromVersion, toVersion, direction, executed);
            }
            catch (Exception ex)
            {
                try
                {
                    session?.AbortTransaction();
                }
                catch { }

                // Failure inside the loop → blame the migration that was executing. Failure AFTER
                // the loop (e.g. CommitTransaction, where executed.Count == migrations.Count) has no
                // single migration to blame (CR-H063). RunFailed is the one producer of that rule now,
                // for every runner (SH-M172).
                throw RunFailed(migrations, executed.Count, direction,
                    "Migration failed. Changes rolled back if session was used.", ex);
            }
            finally
            {
                session?.Dispose();
            }
        }
    }
}
