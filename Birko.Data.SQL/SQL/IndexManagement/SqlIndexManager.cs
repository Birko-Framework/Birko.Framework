using Birko.Data.Patterns.IndexManagement;
using Birko.Data.SQL.Connectors;
using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Birko.Data.SQL.IndexManagement
{
    /// <summary>
    /// SQL implementation of <see cref="IIndexManager"/>.
    /// Scope = table name (required).
    /// Uses information_schema for MySQL; override <see cref="ListIndexesSql"/> and
    /// <see cref="IndexExistsSql"/> for other SQL dialects.
    /// </summary>
    public class SqlIndexManager : IIndexManager
    {
        private readonly AbstractConnectorBase _connector;

        /// <summary>
        /// Gets the underlying connector.
        /// </summary>
        protected AbstractConnectorBase Connector => _connector;

        public SqlIndexManager(AbstractConnectorBase connector)
        {
            _connector = connector ?? throw new ArgumentNullException(nameof(connector));
        }

        /// <inheritdoc />
        public async Task<bool> ExistsAsync(string indexName, string? scope = null, CancellationToken ct = default)
        {
            ValidateScope(scope);
            if (string.IsNullOrWhiteSpace(indexName)) throw new ArgumentException("Index name is required.", nameof(indexName));

            var sql = IndexExistsSql(scope!, indexName);
            var result = false;

            await ExecuteReaderAsync(sql, reader =>
            {
                if (reader.Read())
                {
                    result = reader.GetInt32(0) > 0;
                }
            }, ct).ConfigureAwait(false);

            return result;
        }

        /// <inheritdoc />
        public async Task CreateAsync(IndexDefinition definition, string? scope = null, CancellationToken ct = default)
        {
            ValidateScope(scope);
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            if (string.IsNullOrWhiteSpace(definition.Name)) throw new ArgumentException("Index name is required.", nameof(definition));
            if (definition.Fields == null || definition.Fields.Count == 0) throw new ArgumentException("At least one field is required.", nameof(definition));

            // TASK-245 — one producer. ToSqlIndexDefinition now carries Unique, so the connector's own
            // emitter covers both cases; the parallel CreateUniqueIndexSql family (here plus PostgreSQL and
            // MSSql overrides) existed only because that flag was dropped on the way in, and one of those
            // copies was broken on PostgreSQL.
            var sqlIndex = ToSqlIndexDefinition(definition);

            // TASK-274, criterion 8. This path calls CreateIndexSql DIRECTLY, so it does not pass through
            // AbstractConnector.CreateIndexes and never saw that funnel's RequireExpressiblePredicates
            // check. That was harmless only while this lane carried no predicates — and it now carries them,
            // via Sparse. Without this the refusal would come from the emitter instead, wrapped by
            // InitException into a bare Exception no caller can select by type (TASK-273's reason for
            // refusing ahead of DoDdlCommand).
            _connector.RequireExpressiblePredicates(sqlIndex);

            var sql = _connector.CreateIndexSql(scope!, sqlIndex);

            try
            {
                await ExecuteNonQueryAsync(sql, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (Connector.IsIndexAlreadyExistsException(ex))
            {
                // TASK-249. This path executes through its own connection and deliberately bypasses
                // AbstractConnector.CreateIndexes, so it does not inherit that funnel's 1061 tolerance — and
                // without it IIndexManager.CreateAsync was NON-UNIFORM: an already-present index is a
                // server-side no-op on SQLite/PostgreSQL (IF NOT EXISTS) and MSSql (sys.indexes guard), and
                // threw IndexManagementException on MySQL alone. Same "an opt-out only one provider can
                // honour is a silent divergence" reasoning TASK-245 applied one layer down.
                //
                // Only "already there" is tolerated: an unbuildable index (MySQL 1062) is a different code
                // and still surfaces wrapped below, so nothing about the loud-explicit-call contract changes.
            }
            catch (Exception ex)
            {
                throw new IndexManagementException(
                    $"Failed to create index '{definition.Name}' on table '{scope}'.",
                    definition.Name, scope, ex);
            }
        }

        /// <inheritdoc />
        public async Task DropAsync(string indexName, string? scope = null, CancellationToken ct = default)
        {
            ValidateScope(scope);
            if (string.IsNullOrWhiteSpace(indexName)) throw new ArgumentException("Index name is required.", nameof(indexName));

            var sqlIndex = new Tables.IndexDefinition { Name = indexName };
            var sql = _connector.DropIndexSql(scope!, sqlIndex);

            try
            {
                await ExecuteNonQueryAsync(sql, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (Connector.IsIndexMissingException(ex))
            {
                // TASK-249, the mirror of CreateAsync's tolerance above — and it is here for the same reason
                // the "guard the whole verb family or none of it" rule exists: tolerating "already there" on
                // create while throwing for "already gone" on drop would ship a half-uniform manager.
                //
                // Every other provider's DropIndexSql carries IF EXISTS, so dropping an absent index is a
                // server-side no-op there and nothing reaches the client; MySQL accepts no IF EXISTS, so
                // without this it threw IndexManagementException (1091) on that provider alone.
                //
                // The connector's own DropIndexes does NOT tolerate this — a caller naming a specific index
                // to drop should fail loudly, and the migrations drop step relies on that.
            }
            catch (Exception ex)
            {
                throw new IndexManagementException(
                    $"Failed to drop index '{indexName}' on table '{scope}'.",
                    indexName, scope, ex);
            }
        }

        /// <inheritdoc />
        public virtual async Task<IReadOnlyList<Patterns.IndexManagement.IndexInfo>> ListAsync(string? scope = null, CancellationToken ct = default)
        {
            ValidateScope(scope);

            var sql = ListIndexesSql(scope!);
            var rows = new List<(string IndexName, string ColumnName, bool IsDescending, bool IsUnique, int Ordinal)>();

            await ExecuteReaderAsync(sql, reader =>
            {
                while (reader.Read())
                {
                    // TASK-622: Convert, not GetInt32. SQL Server returns key_ordinal as tinyint (a byte), so GetInt32
                    // threw InvalidCastException and ListAsync never worked on that provider (measured).
                    rows.Add((
                        reader.GetString(0),
                        reader.GetString(1),
                        Convert.ToInt32(reader.GetValue(2)) != 0,
                        Convert.ToInt32(reader.GetValue(3)) != 0,
                        Convert.ToInt32(reader.GetValue(4))
                    ));
                }
            }, ct).ConfigureAwait(false);

            // Group rows by index name → multi-column indexes
            return rows
                .GroupBy(r => r.IndexName)
                .Select(g =>
                {
                    var first = g.First();
                    return new Patterns.IndexManagement.IndexInfo
                    {
                        Name = g.Key,
                        Unique = first.IsUnique,
                        Fields = g.OrderBy(r => r.Ordinal).Select(r => new IndexField
                        {
                            Name = r.ColumnName,
                            IsDescending = r.IsDescending
                        }).ToList()
                    };
                })
                .ToList();
        }

        /// <inheritdoc />
        public async Task<Patterns.IndexManagement.IndexInfo?> GetInfoAsync(string indexName, string? scope = null, CancellationToken ct = default)
        {
            var all = await ListAsync(scope, ct).ConfigureAwait(false);
            return all.FirstOrDefault(i => string.Equals(i.Name, indexName, StringComparison.OrdinalIgnoreCase));
        }

        #region SQL generation (virtual — overridable per dialect)

        /// <summary>
        /// SQL to check if an index exists. Returns a scalar count.
        /// Default uses information_schema.statistics (MySQL).
        /// </summary>
        protected virtual string IndexExistsSql(string tableName, string indexName)
        {
            var safeIndex = SqlLiteral.EscapeLiteral(indexName);
            var safeTable = SqlLiteral.EscapeLiteral(Connector.PhysicalTable(tableName).Name);
            // SH-M227 (TASK-154): information_schema spans every database on the server, so a same-named table in
            // another database answered for this one. DATABASE() is the one the connection's queries resolve in.
            return $"SELECT COUNT(*) FROM information_schema.statistics WHERE table_schema = DATABASE() AND table_name = '{safeTable}' AND index_name = '{safeIndex}'";
        }

        /// <summary>
        /// SQL to list all indexes on a table.
        /// Must return: index_name, column_name, is_descending (0/1), is_unique (0/1), ordinal_position.
        /// </summary>
        protected virtual string ListIndexesSql(string tableName)
        {
            var safeTable = SqlLiteral.EscapeLiteral(Connector.PhysicalTable(tableName).Name);
            // TASK-154: scoped to the connection's database (SH-M227), the primary key left out as the other providers
            // do, and the direction read from `collation` ('D' = descending in MySQL 8) instead of a literal 0 (SH-M244).
            return $@"SELECT index_name, column_name, CASE WHEN collation = 'D' THEN 1 ELSE 0 END AS is_descending, CASE WHEN non_unique = 0 THEN 1 ELSE 0 END AS is_unique, seq_in_index AS ordinal_position
FROM information_schema.statistics
WHERE table_schema = DATABASE() AND table_name = '{safeTable}' AND index_name <> 'PRIMARY'
ORDER BY index_name, seq_in_index";
        }

        // TASK-245 removed CreateUniqueIndexSql (and its PostgreSQL / MSSql overrides). It duplicated
        // AbstractConnectorBase.CreateIndexSql for the Unique case, and the duplication was load-bearing
        // only because ToSqlIndexDefinition dropped the Unique flag. Both halves are fixed: the flag is
        // copied, and the connector emitter is the single producer. If a dialect ever needs a genuinely
        // different unique statement, override CreateIndexSql on that connector so index DDL keeps one
        // producer.

        #endregion

        #region Helpers

        private static void ValidateScope(string? scope)
        {
            if (string.IsNullOrWhiteSpace(scope))
                throw new ArgumentException("Table name (scope) is required for SQL index management.", nameof(scope));
        }

        /// <summary>
        /// Converts a provider-neutral <see cref="IndexDefinition"/> into the SQL one the connector emitter
        /// takes. <c>protected</c> rather than <c>private</c> so the Unique-flag hand-off (TASK-245) can be
        /// pinned offline — every end-to-end assertion for it needs a live server.
        /// </summary>
        protected static Tables.IndexDefinition ToSqlIndexDefinition(IndexDefinition definition)
        {
            // Unique is carried across (TASK-245). Dropping it here is what forced a parallel
            // CreateUniqueIndexSql emitter to exist in three classes, and it is also the root of the
            // separate migrations defect where SqlIndexBuilder.Build() loses .Unique() the same way.
            // TASK-274 — Sparse, ExpireAfter and Properties used to be dropped here in silence, which is the
            // same lost-flag shape TASK-245 fixed for Unique in this very method. Each is now carried or
            // refused:
            //
            //   Sparse       -> a WhereNotNull predicate over the single field (TASK-273's machinery). For a
            //                  compound index it is refused, because Mongo's "any key present" and a SQL
            //                  partial index's "all of them" are different rules and IIndexDefinition does
            //                  not say which Sparse means.
            //   ExpireAfter  -> refused. SQL has no TTL index; a row-expiry policy is a scheduled delete,
            //                  which is a different feature with different failure modes.
            //   Properties   -> refused. The SQL emitter models name, uniqueness, columns and predicates;
            //                  ElasticSearch and RavenDB DO consume Properties, which is why silently
            //                  ignoring it here would make one lane's contract look like another's.
            var sqlDef = new Tables.IndexDefinition { Name = definition.Name, Unique = definition.Unique };

            if (definition.ExpireAfter.HasValue)
            {
                throw Birko.Data.Patterns.Schema.IndexBuilderSupport.Unsupported(
                    "SQL",
                    $"a TTL index ('{definition.Name}', ExpireAfter = {definition.ExpireAfter})",
                    "SQL has no TTL index — expiry is a scheduled delete, not an index property",
                    "Delete expired rows on a schedule (see Birko.BackgroundJobs) instead.");
            }

            // SH-L216: a text, geo or hashed field was built as a plain index with no signal (rule 55).
            if (definition.Fields.FirstOrDefault(f => f.FieldType != Birko.Data.Patterns.IndexManagement.IndexFieldType.Standard) is { } special)
            {
                throw Birko.Data.Patterns.Schema.IndexBuilderSupport.Unsupported(
                    "SQL",
                    $"a {special.FieldType} index field ('{definition.Name}', field '{special.Name}')",
                    "the SQL index emitter builds ordinary B-tree indexes only",
                    "Use a standard field, or the provider's own DDL (a full-text or spatial index).");
            }

            if (definition.Properties != null && definition.Properties.Count > 0)
            {
                throw Birko.Data.Patterns.Schema.IndexBuilderSupport.Unsupported(
                    "SQL",
                    $"index properties ({string.Join(", ", definition.Properties.Keys)})",
                    "the SQL index emitter models only the name, uniqueness, column list and null-predicates",
                    "Remove them, or use the provider's own DDL.");
            }

            if (definition.Sparse)
            {
                if (definition.Fields.Count != 1)
                {
                    throw Birko.Data.Patterns.Schema.IndexBuilderSupport.Unsupported(
                        "SQL",
                        $"a sparse COMPOSITE index ('{definition.Name}', {definition.Fields.Count} fields)",
                        "Mongo's sparse compound index includes a document when ANY key is present while a "
                        + "SQL partial index requires ALL of them, and the contract does not say which "
                        + "Sparse means",
                        "Declare the intent explicitly with [CompositeIndex(..., WhereNotNull = ...)], or "
                        + "drop Sparse for a full index.");
                }
                sqlDef.Predicates.Add(new Tables.IndexPredicate
                {
                    ColumnName = DataBase.ValidateIndexFieldIdentifier(definition.Fields[0].Name),
                    RequireNull = false,
                });
            }
            // TASK-636: the portable predicates are TASK-273's own, carried as they are; the connector refuses what it cannot
            // express (MySQL), as for a [IndexedField(WhereNull = …)].
            definition.RequireCoherentPredicates();
            foreach (var (fieldName, requireNull) in definition.WhereNotNull.Select(f => (f, false)).Concat(definition.WhereNull.Select(f => (f, true))))
            {
                if (sqlDef.Predicates.Any(p => p.ColumnName == fieldName && p.RequireNull == requireNull)) continue;
                sqlDef.Predicates.Add(new Tables.IndexPredicate
                {
                    ColumnName = DataBase.ValidateIndexFieldIdentifier(fieldName),
                    RequireNull = requireNull,
                });
            }
            int order = 0;
            foreach (var field in definition.Fields)
            {
                sqlDef.Columns.Add(new Tables.IndexColumn
                {
                    // Interpolated BARE into CREATE INDEX (TASK-245), and these names come from the caller
                    // rather than from table metadata — so they get the shared bare-identifier check.
                    ColumnName = DataBase.ValidateIndexFieldIdentifier(field.Name),
                    IsDescending = field.IsDescending,
                    Order = order++
                });
            }
            return sqlDef;
        }

        /// <summary>
        /// Opens a new connection using the connector's settings.
        /// </summary>
        protected DbConnection CreateConnection()
        {
            return _connector.CreateConnection(_connector.Settings);
        }

        /// <summary>
        /// TASK-1171 (SH-L215, rules 6 and 7): the caller's open transaction on this database (a <c>SqlUnitOfWork</c>,
        /// <c>RunInTransactionAsync</c>, a migration's boundary), joined when the provider's DDL is transactional, so an index
        /// created by a migration that then fails is rolled back with it, and <see cref="ExistsAsync"/> sees uncommitted DDL.
        /// The statements ran on a connection of their own, outside it. Where DDL is not transactional (MySQL commits the open
        /// transaction before and after every DDL statement, rule 35) the connector's own DDL policy holds: the statement runs
        /// on its own connection and commits independently, as <see cref="AbstractConnector.DdlSurvivesRollback"/> reports,
        /// rather than committing the caller's transaction for it. On MySQL that statement also waits for any open transaction
        /// that has touched the same table (a metadata lock), so create such an index before or after that transaction.
        /// </summary>
        private AmbientSqlTransaction.Entry? JoinableTransaction
            => _connector.SupportsTransactionalDdl ? AmbientSqlTransaction.Find(_connector.Settings?.GetId()) : null;

        protected async Task ExecuteNonQueryAsync(string sql, CancellationToken ct)
        {
            if (JoinableTransaction is { } ambient)
            {
                using var joined = ambient.Connection.CreateCommand();
                joined.Transaction = ambient.Transaction;
                joined.CommandText = sql;
                Announce(joined);
                await joined.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
                return;
            }
            using var connection = CreateConnection();
            await connection.OpenAsync(ct).ConfigureAwait(false);
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            Announce(command);
            await command.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }

        /// <summary>
        /// TASK-875: these statements run on a connection of this manager's own, outside the connector's runners, and
        /// reached <c>OnExecute</c> on no provider (measured). A connector without the event has nothing to announce to.
        /// </summary>
        private void Announce(DbCommand command) => (_connector as AbstractConnector)?.AnnounceCommand(command);

        protected async Task ExecuteReaderAsync(string sql, Action<DbDataReader> readAction, CancellationToken ct)
        {
            if (JoinableTransaction is { } ambient)
            {
                using var joined = ambient.Connection.CreateCommand();
                joined.Transaction = ambient.Transaction;
                joined.CommandText = sql;
                Announce(joined);
                using var joinedReader = await joined.ExecuteReaderAsync(ct).ConfigureAwait(false);
                readAction(joinedReader);
                return;
            }
            using var connection = CreateConnection();
            await connection.OpenAsync(ct).ConfigureAwait(false);
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            Announce(command);
            using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);
            readAction(reader);
        }

        #endregion
    }
}
