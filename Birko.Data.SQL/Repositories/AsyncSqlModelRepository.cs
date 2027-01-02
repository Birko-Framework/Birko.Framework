using System;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.Stores;
using Birko.Data.Stores;

namespace Birko.Data.SQL.Repositories
{
    /// <summary>
    /// An async bulk repository over any provider's SQL store (TASK-988), for code that does not name its provider.
    /// <see cref="AsyncDataBaseModelRepository{TConnector, T}"/> needs the connector type, and class generics are
    /// invariant, so it cannot take a store whose connector type the caller does not know.
    /// </summary>
    public class AsyncSqlModelRepository<T> : Data.Repositories.AbstractAsyncBulkRepository<T>
        where T : Data.Models.AbstractModel
    {
        public AsyncSqlModelRepository(IAsyncSqlBulkStore<T> store)
            : base(null)
        {
            Store = store ?? throw new ArgumentNullException(nameof(store));
        }

        /// <summary>The store's connector (shared by every store of its database).</summary>
        /// <remarks>
        /// TASK-1130: found through store decorators, as every other SQL repository finds its connector; it read
        /// <c>Store as ISqlConnectedStore</c>, so a subclass that wraps its store got null.
        /// The backend store past every decorator (tenant, soft delete, localization, audit): for native features only, never
        /// a portable read or write (TASK-125; see <c>StoreExtensions.GetUnwrappedStore</c>).
        /// </remarks>
        public AbstractConnector? Connector => Store?.GetUnwrappedStore<T, ISqlConnectedStore>()?.Connector;
    }
}
