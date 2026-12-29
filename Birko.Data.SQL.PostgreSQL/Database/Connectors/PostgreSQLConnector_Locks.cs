namespace Birko.Data.SQL.Connectors
{
    public partial class PostgreSQLConnector
    {
        /// <summary>TASK-1157: <c>FOR UPDATE</c>, or <c>FOR UPDATE SKIP LOCKED</c>, after the read's LIMIT.</summary>
        protected override string RowLockedSelect(string selectSql, string tableIdentifier, RowLockWait wait)
            => selectSql + (wait == RowLockWait.SkipLocked ? " FOR UPDATE SKIP LOCKED" : " FOR UPDATE");

        /// <summary>TASK-1157: <c>pg_advisory_xact_lock</c> (or its try and shared forms) on the name's 64-bit key.</summary>
        protected override NamedLockStatement TransactionLockStatement(string name, NamedLockMode mode, bool tryOnly)
            => Advisory(name, "xact_", mode, tryOnly);

        /// <summary>TASK-1157: <c>pg_advisory_lock</c> (or its try and shared forms), held by the session.</summary>
        protected override NamedLockStatement SessionLockStatement(string name, NamedLockMode mode, bool tryOnly)
            => Advisory(name, "", mode, tryOnly);

        /// <summary>TASK-1157: <c>pg_advisory_unlock</c> / <c>pg_advisory_unlock_shared</c>.</summary>
        protected override NamedLockStatement SessionUnlockStatement(string name, NamedLockMode mode)
            => new($"SELECT pg_advisory_unlock{(mode == NamedLockMode.Shared ? "_shared" : "")}(@lock)", NamedLockKey(name), _ => true);

        private static NamedLockStatement Advisory(string name, string scope, NamedLockMode mode, bool tryOnly)
        {
            var function = $"pg_{(tryOnly ? "try_" : "")}advisory_{scope}lock{(mode == NamedLockMode.Shared ? "_shared" : "")}";
            return new NamedLockStatement($"SELECT {function}(@lock)", NamedLockKey(name),
                tryOnly ? answer => answer is bool taken && taken : _ => true);
        }
    }
}
