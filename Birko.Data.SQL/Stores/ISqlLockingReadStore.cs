using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Birko.Data.SQL.Connectors;
using Birko.Data.Stores;

namespace Birko.Data.SQL.Stores
{
    /// <summary>
    /// TASK-1157 (the user's decision: SQL only): a read that locks the rows it returns until the transaction ends. The
    /// document stores do not implement it, since none can lock rows inside a transaction; claim rows there with a
    /// conditional update (<c>UpdateIfAsync</c>). PostgreSQL, MySQL and SQL Server answer it; SQLite refuses by name.
    /// </summary>
    public interface ISqlLockingReadStore<T> where T : Models.AbstractModel
    {
        /// <summary>
        /// Up to <paramref name="limit"/> entities matching <paramref name="filter"/>, in <paramref name="orderBy"/> order,
        /// locked until the current transaction ends (a <c>SqlUnitOfWork</c>, the store's transaction context or
        /// <c>RunInTransactionAsync</c>; refused outside one). Continue after the last key taken with a condition on the key.
        /// </summary>
        Task<IReadOnlyList<T>> ReadLockedAsync(Expression<Func<T, bool>>? filter, OrderBy<T>? orderBy, int limit,
            RowLockWait wait = RowLockWait.Wait, CancellationToken ct = default);
    }
}
