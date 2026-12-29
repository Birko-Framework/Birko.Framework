using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Birko.Data.SQL.Connectors
{
    /// <summary>TASK-1157: what a locking read does with a row another transaction has locked.</summary>
    public enum RowLockWait
    {
        /// <summary>Wait until the other transaction ends (PostgreSQL / MySQL <c>FOR UPDATE</c>, SQL Server <c>UPDLOCK</c>).</summary>
        Wait,
        /// <summary>Leave it out and return the rows nobody holds (<c>SKIP LOCKED</c>, SQL Server <c>READPAST</c>): a work queue's form.</summary>
        SkipLocked,
    }

    /// <summary>TASK-1157: whether a named lock excludes every other holder or only exclusive ones.</summary>
    public enum NamedLockMode
    {
        Exclusive,
        Shared,
    }

    /// <summary>
    /// TASK-1157: one provider statement taking (or trying to take) a named lock. <see cref="Sql"/> names the lock as the
    /// parameter <c>@lock</c>, bound to <see cref="Lock"/>; <see cref="Acquired"/> reads the statement's scalar answer.
    /// </summary>
    public sealed record NamedLockStatement(string Sql, object Lock, Func<object?, bool> Acquired);

    public abstract partial class AbstractConnector
    {
        private const string NoTransaction =
            "holds its lock until the transaction ends, so it runs only inside one: a SqlUnitOfWork, a store's transaction "
            + "context or RunInTransactionAsync. Outside a transaction the lock would end with the statement. (TASK-1157)";

        /// <summary>
        /// TASK-1157 (asked by FinStat, a table used as a work queue): reads up to <paramref name="limit"/> rows of
        /// <paramref name="type"/> matching <paramref name="conditions"/>, in <paramref name="orderFields"/> order, and locks
        /// them until the current transaction ends. Another worker's locking read of the same rows waits, or skips them
        /// (<see cref="RowLockWait.SkipLocked"/>). "Continue after the last key taken" is a condition on the key.
        /// <para>
        /// The statement is the ordinary read's (<c>CreateSelectCommand</c>: the same filter, sort keys and paging) with the
        /// provider's lock clause (<see cref="RowLockedSelect"/>). It runs only inside a transaction for this connector's
        /// settings, and refuses otherwise; a provider with no row-locking read refuses by name (SQLite). It never reads
        /// without the lock.
        /// </para>
        /// </summary>
        public async Task<IReadOnlyList<object>> SelectLockedAsync(
            Type type,
            IEnumerable<Conditions.Condition>? conditions,
            IDictionary<string, bool>? orderFields,
            int limit,
            RowLockWait wait = RowLockWait.Wait,
            CancellationToken ct = default)
        {
            if (type == null) throw new ArgumentNullException(nameof(type));
            if (limit < 1) throw new ArgumentOutOfRangeException(nameof(limit), limit, "A locking read takes at least one row.");
            var ambient = AmbientTransaction ?? throw new InvalidOperationException("A locking read " + NoTransaction);

            var table = LoadUsableTable(type);
            var fields = new Dictionary<int, string>();
            var i = 0;
            foreach (var kvp in table.GetSelectFields(true)) fields.Add(i++, kvp.Value);
            orderFields = ExactOrderFields(new[] { table }, orderFields); // TASK-1150: the ordinary read's order
            var names = new List<string> { table.Name };
            var terms = conditions?.ToList();
            RequireUsableStatementColumns(names, null, terms); // TASK-891
            // With a limit an IN list past the provider's limit cannot be split (the rows would not be the first N), so the
            // planner refuses it; otherwise the read is the one statement below.
            PlanInListChunks("locking read", terms, (command, chunk) => CreateSelectCommand(command, names, fields, chunk, orderFields, limit, null),
                SortOrPageReason(orderFields, limit, null)).ThrowIfRefused();

            var factory = DataBase.GetOrCreateInstanceFactory(type);
            var fieldSet = DataBase.LoadFields(type);
            var rows = new List<object>();
            string? commandText = null;
            await using var command = ambient.Connection.CreateCommand();
            command.Transaction = ambient.Transaction;
            CreateSelectCommand(command, names, fields, terms, orderFields, limit, null);
            command.CommandText = RowLockedSelect(command.CommandText, TableIdentifier(table.Name), wait); // refuses before anything runs
            try
            {
                AnnounceCommand(command, out commandText);
                await using var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);
                while (await reader.ReadAsync(ct).ConfigureAwait(false))
                {
                    var data = factory();
                    DataBase.Read(fieldSet, reader, data, 0);
                    rows.Add(data);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                InitException(ex, commandText);
            }
            return rows;
        }

        /// <summary>
        /// TASK-1157: <paramref name="selectSql"/> (a single-table read of <paramref name="tableIdentifier"/>) with this
        /// provider's row-lock clause. A provider with no row-locking read refuses by name; a provider that cannot place the
        /// clause refuses too, never returning the read without it.
        /// </summary>
        protected virtual string RowLockedSelect(string selectSql, string tableIdentifier, RowLockWait wait)
            => throw new NotSupportedException($"{GetType().Name} has no row-locking read (TASK-1157: it is offered on PostgreSQL, "
                + "MySQL and SQL Server). Claim rows with a conditional update (UpdateIfAsync) instead.");

        /// <summary>
        /// TASK-1157: takes the named lock <paramref name="name"/> for the current transaction, waiting until it is free; it
        /// is released when the transaction ends. Runs only inside a transaction for this connector's settings. A provider
        /// without a transaction-scoped named lock refuses by name (MySQL's are session-scoped, SQLite has none).
        /// </summary>
        public async Task AcquireTransactionLockAsync(string name, NamedLockMode mode = NamedLockMode.Exclusive, CancellationToken ct = default)
        {
            if (!await TransactionLockCoreAsync(name, mode, tryOnly: false, ct).ConfigureAwait(false))
                throw new InvalidOperationException($"The named lock '{name}' was not acquired. (TASK-1157)");
        }

        /// <summary>TASK-1157: as <see cref="AcquireTransactionLockAsync"/>, answering at once: false when another holds it.</summary>
        public Task<bool> TryAcquireTransactionLockAsync(string name, NamedLockMode mode = NamedLockMode.Exclusive, CancellationToken ct = default)
            => TransactionLockCoreAsync(name, mode, tryOnly: true, ct);

        /// <summary>
        /// TASK-1157: takes the named lock <paramref name="name"/> for a session: a connection of its own, held open until the
        /// returned handle is disposed, which releases the lock explicitly before the connection goes back to the pool. A holder
        /// whose process dies loses it with its connections. Waits until the lock is free. A provider without a session lock refuses by name (SQLite).
        /// </summary>
        public async Task<IAsyncDisposable> AcquireSessionLockAsync(string name, NamedLockMode mode = NamedLockMode.Exclusive, CancellationToken ct = default)
            => await SessionLockCoreAsync(name, mode, tryOnly: false, ct).ConfigureAwait(false)
               ?? throw new InvalidOperationException($"The named lock '{name}' was not acquired. (TASK-1157)");

        /// <summary>TASK-1157: as <see cref="AcquireSessionLockAsync"/>, answering at once: null when another holds it.</summary>
        public Task<IAsyncDisposable?> TryAcquireSessionLockAsync(string name, NamedLockMode mode = NamedLockMode.Exclusive, CancellationToken ct = default)
            => SessionLockCoreAsync(name, mode, tryOnly: true, ct);

        /// <summary>TASK-1157: the provider's statement taking a transaction-scoped named lock. Refuses by name by default.</summary>
        protected virtual NamedLockStatement TransactionLockStatement(string name, NamedLockMode mode, bool tryOnly)
            => throw new NotSupportedException($"{GetType().Name} has no transaction-scoped named lock (TASK-1157: PostgreSQL and "
                + "SQL Server have one; MySQL's named locks are session-scoped, use AcquireSessionLockAsync).");

        /// <summary>TASK-1157: the provider's statement taking a session-scoped named lock. Refuses by name by default.</summary>
        protected virtual NamedLockStatement SessionLockStatement(string name, NamedLockMode mode, bool tryOnly)
            => throw new NotSupportedException($"{GetType().Name} has no named lock (TASK-1157: it is offered on PostgreSQL, "
                + "MySQL and SQL Server).");

        /// <summary>TASK-1157: the provider's statement releasing a session-scoped named lock (parameter <c>@lock</c>).</summary>
        protected virtual NamedLockStatement SessionUnlockStatement(string name, NamedLockMode mode)
            => throw new NotSupportedException($"{GetType().Name} has no named lock. (TASK-1157)");

        /// <summary>TASK-1157: a name as a 64-bit key, for providers whose locks take a number (PostgreSQL): SHA-256's first 8 bytes.</summary>
        protected static long NamedLockKey(string name)
            => BitConverter.ToInt64(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(name)), 0);

        private async Task<bool> TransactionLockCoreAsync(string name, NamedLockMode mode, bool tryOnly, CancellationToken ct)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("A named lock needs a name.", nameof(name));
            var statement = TransactionLockStatement(name, mode, tryOnly);
            var ambient = AmbientTransaction ?? throw new InvalidOperationException("A transaction-scoped named lock " + NoTransaction);
            return await RunLockStatementAsync(ambient.Connection, ambient.Transaction, statement, ct).ConfigureAwait(false);
        }

        private async Task<IAsyncDisposable?> SessionLockCoreAsync(string name, NamedLockMode mode, bool tryOnly, CancellationToken ct)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("A named lock needs a name.", nameof(name));
            var statement = SessionLockStatement(name, mode, tryOnly);
            var unlock = SessionUnlockStatement(name, mode);
            var connection = CreateConnection(_settings);
            try
            {
                await connection.OpenAsync(ct).ConfigureAwait(false);
                if (!await RunLockStatementAsync(connection, null, statement, ct).ConfigureAwait(false))
                {
                    await connection.DisposeAsync().ConfigureAwait(false);
                    return null;
                }
                return new SessionLock(this, connection, unlock);
            }
            catch
            {
                await connection.DisposeAsync().ConfigureAwait(false); // an abandoned request ends with its connection
                throw;
            }
        }

        private async Task<bool> RunLockStatementAsync(DbConnection connection, DbTransaction? transaction, NamedLockStatement statement, CancellationToken ct)
        {
            string? commandText = null;
            try
            {
                await using var command = connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = statement.Sql;
                var parameter = command.CreateParameter();
                parameter.ParameterName = "@lock";
                parameter.Value = statement.Lock;
                command.Parameters.Add(parameter);
                AnnounceCommand(command, out commandText);
                return statement.Acquired(await command.ExecuteScalarAsync(ct).ConfigureAwait(false));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                InitException(ex, commandText);
                throw; // InitException rethrows; the compiler cannot see it
            }
        }

        /// <summary>A held session lock: its own connection, released (and closed) once, on disposal.</summary>
        private sealed class SessionLock : IAsyncDisposable
        {
            private readonly AbstractConnector _owner;
            private DbConnection? _connection;
            private readonly NamedLockStatement _unlock;

            public SessionLock(AbstractConnector owner, DbConnection connection, NamedLockStatement unlock)
            {
                _owner = owner;
                _connection = connection;
                _unlock = unlock;
            }

            public async ValueTask DisposeAsync()
            {
                var connection = Interlocked.Exchange(ref _connection, null);
                if (connection == null) return;
                try { await _owner.RunLockStatementAsync(connection, null, _unlock, CancellationToken.None).ConfigureAwait(false); }
                finally { await connection.DisposeAsync().ConfigureAwait(false); } // closing releases it as well
            }
        }
    }
}
