using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Birko.Data.SQL.Connectors
{
    public abstract partial class AbstractAsyncConnector
    {
        /// <summary>TASK-1153: the row-by-row default for a streamed bulk insert's chunk, asynchronously.</summary>
        protected override async Task BulkInsertChunkAsync(Type type, IReadOnlyList<object> models, CancellationToken ct)
        {
            foreach (var model in models)
            {
                ct.ThrowIfCancellationRequested();
                await InsertAsync(type, model, ct).ConfigureAwait(false);
            }
        }

        public Task InsertAsync(object model, CancellationToken ct = default)
        {
            if (model != null)
            {
                return InsertAsync(model.GetType(), model, ct);
            }
            return Task.CompletedTask;
        }

        public Task InsertAsync(Type type, object model, CancellationToken ct = default)
        {
            return InsertAsync(LoadUsableTable(type), model, ct);
        }

        public Task InsertAsync(Tables.Table table, object model, CancellationToken ct = default)
        {
            RequireUsableTable(table); // TASK-891
            RequireUtcWritable(table);   // TASK-1028
            if (model != null)
            {
                return InsertAsync(table, new[] { FitStoredValues(table.Fields.Values, DataBase.Write(table.Fields.Select(f => f.Value), model)) }, ct);
            }
            return Task.CompletedTask;
        }

        public Task InsertAsync(Tables.Table table, IDictionary<string, object> values, CancellationToken ct = default)
        {
            RequireUsableTable(table); // TASK-891
            RequireUtcWritable(table);   // TASK-1028
            var tableName = table.Name;
            return InsertAsync(tableName, values, ct);
        }

        public Task InsertAsync(Tables.Table table, IEnumerable<object> models, CancellationToken ct = default)
        {
            RequireUsableTable(table); // TASK-891
            RequireUtcWritable(table);   // TASK-1028
            if (models != null && models.Any() && models.Any(x => x != null))
            {
                var tableName = table.Name;
                return InsertAsync(tableName, models.Where(x => x != null).Select(x => FitStoredValues(table.Fields.Values, DataBase.Write(table.Fields.Select(f => f.Value), x))), ct);
            }
            return Task.CompletedTask;
        }

        private Task InsertAsync(string tableName, IDictionary<string, object> values, CancellationToken ct)
        {
            return InsertAsync(tableName, new[] { values }, ct);
        }

        public Task InsertAsync(Tables.Table table, IEnumerable<IDictionary<string, object>> values, CancellationToken ct = default)
        {
            RequireUsableTable(table); // TASK-891
            RequireUtcWritable(table);   // TASK-1028
            var tableName = table.Name;
            return InsertAsync(tableName, values, ct);
        }

        /// <remarks>
        /// Not virtual since TASK-891 (rule 12): it refuses a column the provider rejects, and an override would skip that. None
        /// was found in the framework or the consumer repos.
        /// </remarks>
        public async Task InsertAsync(string tableName, IEnumerable<IDictionary<string, object>> values, CancellationToken ct = default)
        {
            RequireUtcWritable(tableName);   // TASK-1028
            if (values == null) return;
            // Materialize once: values is enumerated for the guard, the first-row schema, and the
            // per-row bind, and a one-shot/lazy source would otherwise be walked repeatedly.
            var rows = values as IReadOnlyList<IDictionary<string, object>> ?? values.ToList();
            if (rows.Count == 0 || !rows.All(x => x.Any())) return;

            var first = rows[0];
            // The INSERT column list and parameter names are built from the first row, and every row
            // rebinds parameters by key; a row with a different key set would silently mis-bind (a
            // missing key leaves the prior row's stale value, an extra key binds an unused parameter).
            // Require key-set equality rather than mis-binding heterogeneous dictionaries. (CR-L174)
            var expectedKeys = new HashSet<string>(first.Keys);
            foreach (var row in rows)
            {
                if (!expectedKeys.SetEquals(row.Keys))
                {
                    throw new ArgumentException(
                        "All rows in a bulk insert must have the same column set as the first row.",
                        nameof(values));
                }
            }
            // TASK-891 — see the sync twin.
            RequireUsableStatementColumns(new[] { tableName }, first.Keys, null);

            await DoCommandWithTransactionAsync(async (command) =>
            {
                command.CommandText = "INSERT INTO " + TableIdentifier(tableName)
                            + " (" + string.Join(", ", first.Keys) + ")"
                            + " VALUES"
                            + " (" + string.Join(", ", first.Keys.Select(x => "@" + x.Replace(".", string.Empty))) + ")";
                foreach (var kvp in first)
                {
                    AddParameter(command, "@" + kvp.Key.Replace(".", string.Empty), kvp.Value);
                }
                await Task.CompletedTask;
            }, async (command) =>
            {
                for (var i = 0; i < rows.Count; i++)
                {
                    foreach (var kvp in rows[i])
                    {
                        AddParameter(command, "@" + kvp.Key.Replace(".", string.Empty), kvp.Value);
                    }
                    // TASK-875: the runner announced the first row; every further row is a statement sent too.
                    if (i > 0) AnnounceCommand(command);
                    await command.ExecuteNonQueryAsync(ct);
                }
            }, true, ct);   // TASK-724: the token reaches the write gate and the open; a waiting insert could not be cancelled
        }
    }
}
