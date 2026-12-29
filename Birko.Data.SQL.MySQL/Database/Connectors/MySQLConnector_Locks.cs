using System;

namespace Birko.Data.SQL.Connectors
{
    public partial class MySQLConnector
    {
        /// <summary>TASK-1157: <c>FOR UPDATE</c>, or <c>FOR UPDATE SKIP LOCKED</c> (MySQL 8), after the read's LIMIT.</summary>
        protected override string RowLockedSelect(string selectSql, string tableIdentifier, RowLockWait wait)
            => selectSql + (wait == RowLockWait.SkipLocked ? " FOR UPDATE SKIP LOCKED" : " FOR UPDATE");

        // No transaction-scoped named lock: MySQL's GET_LOCK belongs to the session, so the base refuses by name.

        /// <summary>TASK-1157: <c>GET_LOCK(name, -1)</c> (wait) or <c>GET_LOCK(name, 0)</c> (try); exclusive only.</summary>
        protected override NamedLockStatement SessionLockStatement(string name, NamedLockMode mode, bool tryOnly)
        {
            if (mode == NamedLockMode.Shared)
                throw new NotSupportedException("MySQL has no shared named lock: GET_LOCK is exclusive. (TASK-1157)");
            return new NamedLockStatement($"SELECT GET_LOCK(@lock, {(tryOnly ? 0 : -1)})", LockName(name),
                answer => answer is not null && answer is not DBNull && Convert.ToInt64(answer) == 1);
        }

        /// <summary>TASK-1157: <c>RELEASE_LOCK(name)</c>.</summary>
        protected override NamedLockStatement SessionUnlockStatement(string name, NamedLockMode mode)
            => new("SELECT RELEASE_LOCK(@lock)", LockName(name), _ => true);

        /// <summary>A MySQL lock name is at most 64 characters: a longer one is replaced by a hash of it.</summary>
        private static string LockName(string name)
            => name.Length <= 64 ? name : "birko:" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(name)))[..58];
    }
}
