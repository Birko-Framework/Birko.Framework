using System.Data.Common;

namespace Birko.Data.SQL.Stores;

/// <summary>
/// SQL transaction context holding a shared connection and transaction.
/// Used by ITransactionalStore and IUnitOfWork to coordinate operations
/// across multiple stores within a single database transaction.
/// </summary>
public sealed class SqlTransactionContext
{
    public DbConnection Connection { get; }
    public DbTransaction Transaction { get; }

    /// <exception cref="System.ArgumentNullException">Either argument is null (SH-L390, TASK-327): refused here, where the
    /// cause is, not as a NullReferenceException at an enlisted store's first command.</exception>
    public SqlTransactionContext(DbConnection connection, DbTransaction transaction)
    {
        System.ArgumentNullException.ThrowIfNull(connection);
        System.ArgumentNullException.ThrowIfNull(transaction);
        Connection = connection;
        Transaction = transaction;
    }
}
