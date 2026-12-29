using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Birko.Data.SQL.Connectors
{
    public abstract partial class AbstractConnector
    {
        /// <summary>
        /// TASK-1153: how many rows of a streamed bulk insert are held at once and handed to
        /// <see cref="BulkInsertChunkAsync"/>. Memory stays bounded by this, whatever the stream's length.
        /// </summary>
        protected virtual int BulkInsertStreamChunkSize => 5000;

        /// <summary>
        /// TASK-1153 (asked by FinStat, an import of up to 100,000 records): inserts the rows of an asynchronous stream, read
        /// as they arrive in chunks of <see cref="BulkInsertStreamChunkSize"/>, each written by the provider's native bulk
        /// path (<see cref="BulkInsertChunkAsync"/>: COPY, multi-row INSERT, SqlBulkCopy).
        /// <para>
        /// Every chunk is written in ONE transaction: the caller's when one is open (a unit of work, a store's boundary),
        /// else one opened here (<see cref="RunAtomicallyAsync{TResult}"/>), so a failure part-way rolls back every row
        /// already written. Nothing is retried: a stream is read once, and re-running the write after rows were taken from
        /// it would insert only the rest (rule 66). An empty stream opens nothing.
        /// </para>
        /// </summary>
        public async Task BulkInsertAsync(Type type, IAsyncEnumerable<object> models, CancellationToken ct = default)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            if (models == null) return;

            await using var rows = models.GetAsyncEnumerator(ct);
            if (!await rows.MoveNextAsync().ConfigureAwait(false)) return;
            LoadUsableTable(type); // TASK-901: a rejected column name is refused before anything is written

            var chunkSize = Math.Max(1, BulkInsertStreamChunkSize);
            await RunAtomicallyAsync(async () =>
            {
                var more = true;
                while (more)
                {
                    ct.ThrowIfCancellationRequested();
                    var chunk = new List<object>(chunkSize);
                    do
                    {
                        if (rows.Current != null) chunk.Add(rows.Current);
                        more = await rows.MoveNextAsync().ConfigureAwait(false);
                    }
                    while (more && chunk.Count < chunkSize);
                    if (chunk.Count > 0) await BulkInsertChunkAsync(type, chunk, ct).ConfigureAwait(false);
                }
                return true;
            }, ct).ConfigureAwait(false);
        }

        /// <summary>
        /// TASK-1153: writes one chunk of a streamed bulk insert, inside the transaction <see cref="BulkInsertAsync(Type, IAsyncEnumerable{object}, CancellationToken)"/>
        /// holds open. A provider with a native bulk path overrides this with it; the default inserts row by row.
        /// </summary>
        protected virtual Task BulkInsertChunkAsync(Type type, IReadOnlyList<object> models, CancellationToken ct)
        {
            foreach (var model in models)
            {
                ct.ThrowIfCancellationRequested();
                Insert(type, model);
            }
            return Task.CompletedTask;
        }
    }
}
