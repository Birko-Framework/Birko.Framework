using System;
using System.Threading;
using System.Threading.Tasks;
using Birko.Data.SQL.Stores;

namespace Birko.Data.SQL.Connectors
{
    public abstract partial class AbstractConnector
    {
        /// <summary>
        /// TASK-1154 (asked by FinStat): runs <paramref name="body"/> with ONE connection and ONE transaction, so several
        /// statements share them: a temporary table created by one is read by the next, a lock taken by one is held for the
        /// rest, and a provider's own API (Npgsql's binary COPY) can be used on the same connection.
        /// <para>
        /// Inside an open boundary for this database (a <c>SqlUnitOfWork</c>, a store's transaction context, another
        /// <c>RunInTransaction</c>) the body runs on that boundary's connection and transaction, and its owner commits or
        /// rolls back. Otherwise one connection and transaction are opened here, committed when the body returns and rolled
        /// back when it throws (also when cancelled).
        /// </para>
        /// <para>
        /// The transaction is published as the ambient one for the body's duration, so a store built from the same settings
        /// joins it, and a store's lazy schema-ensure inside it participates (rules 6 and 7). The body must not commit,
        /// roll back or dispose the connection or the transaction it is given; it creates its commands on
        /// <see cref="SqlTransactionContext.Connection"/> with <see cref="SqlTransactionContext.Transaction"/> set.
        /// </para>
        /// </summary>
        public Task<TResult> RunInTransactionAsync<TResult>(Func<SqlTransactionContext, Task<TResult>> body, CancellationToken ct = default)
        {
            if (body == null) throw new ArgumentNullException(nameof(body));
            return RunAtomicallyAsync(() => body(CurrentTransactionContext()), ct);
        }

        /// <inheritdoc cref="RunInTransactionAsync{TResult}(Func{SqlTransactionContext, Task{TResult}}, CancellationToken)"/>
        public Task RunInTransactionAsync(Func<SqlTransactionContext, Task> body, CancellationToken ct = default)
        {
            if (body == null) throw new ArgumentNullException(nameof(body));
            return RunInTransactionAsync<bool>(async context =>
            {
                await body(context).ConfigureAwait(false);
                return true;
            }, ct);
        }

        /// <inheritdoc cref="RunInTransactionAsync{TResult}(Func{SqlTransactionContext, Task{TResult}}, CancellationToken)"/>
        public TResult RunInTransaction<TResult>(Func<SqlTransactionContext, TResult> body)
        {
            if (body == null) throw new ArgumentNullException(nameof(body));
            return RunAtomically(() => body(CurrentTransactionContext()));
        }

        /// <inheritdoc cref="RunInTransactionAsync{TResult}(Func{SqlTransactionContext, Task{TResult}}, CancellationToken)"/>
        public void RunInTransaction(Action<SqlTransactionContext> body)
        {
            if (body == null) throw new ArgumentNullException(nameof(body));
            RunInTransaction(context =>
            {
                body(context);
                return true;
            });
        }

        /// <summary>The ambient boundary the body runs in: the caller's, or the one <c>RunAtomically</c> just opened.</summary>
        private SqlTransactionContext CurrentTransactionContext()
        {
            var ambient = AmbientTransaction
                ?? throw new InvalidOperationException("No transaction is open for this connector's settings.");
            return new SqlTransactionContext(ambient.Connection, ambient.Transaction);
        }
    }
}
