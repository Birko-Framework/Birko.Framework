using System;

namespace Birko.Data.SQL.Connectors
{
    public partial class MSSqlConnector
    {
        /// <summary>
        /// TASK-1157: the table hint <c>WITH (UPDLOCK, ROWLOCK)</c>, plus <c>READPAST</c> to skip locked rows, after the read's
        /// one <c>FROM</c> table. A statement where that table is not found exactly once is refused, never run unlocked.
        /// </summary>
        protected override string RowLockedSelect(string selectSql, string tableIdentifier, RowLockWait wait)
        {
            var from = "FROM " + tableIdentifier;
            var at = selectSql.IndexOf(from, StringComparison.Ordinal);
            if (at < 0 || selectSql.IndexOf(from, at + from.Length, StringComparison.Ordinal) >= 0)
                throw new InvalidOperationException($"The locking read could not place its table hint in: {selectSql} (TASK-1157)");
            var hint = wait == RowLockWait.SkipLocked ? " WITH (UPDLOCK, ROWLOCK, READPAST)" : " WITH (UPDLOCK, ROWLOCK)";
            // A table hint follows the table's alias when it has one: the read writes "FROM [T] AS T" (measured).
            var end = at + from.Length;
            var alias = System.Text.RegularExpressions.Regex.Match(selectSql.Substring(end), @"^\s+AS\s+(\[[^\]]+\]|[A-Za-z_][A-Za-z0-9_]*)");
            if (alias.Success) end += alias.Length;
            return selectSql.Insert(end, hint);
        }

        /// <summary>TASK-1157: <c>sp_getapplock</c> owned by the transaction; a try waits 0 ms.</summary>
        protected override NamedLockStatement TransactionLockStatement(string name, NamedLockMode mode, bool tryOnly)
            => AppLock(name, "Transaction", mode, tryOnly);

        /// <summary>TASK-1157: <c>sp_getapplock</c> owned by the session.</summary>
        protected override NamedLockStatement SessionLockStatement(string name, NamedLockMode mode, bool tryOnly)
            => AppLock(name, "Session", mode, tryOnly);

        /// <summary>TASK-1157: <c>sp_releaseapplock</c> for the session.</summary>
        protected override NamedLockStatement SessionUnlockStatement(string name, NamedLockMode mode)
            => new("EXEC sp_releaseapplock @Resource = @lock, @LockOwner = N'Session'; SELECT 0;", LockName(name), _ => true);

        private static NamedLockStatement AppLock(string name, string owner, NamedLockMode mode, bool tryOnly)
            => new($"DECLARE @r int; EXEC @r = sp_getapplock @Resource = @lock, @LockMode = N'{(mode == NamedLockMode.Shared ? "Shared" : "Exclusive")}', "
                   + $"@LockOwner = N'{owner}', @LockTimeout = {(tryOnly ? 0 : -1)}; SELECT @r;",
                LockName(name),
                answer => answer is not null && answer is not DBNull && Convert.ToInt32(answer) >= 0);

        /// <summary>An application-lock resource is at most 255 characters: a longer name is replaced by a hash of it.</summary>
        private static string LockName(string name)
            => name.Length <= 255 ? name : "birko:" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(name)));
    }
}
