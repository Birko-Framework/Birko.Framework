using System;
using Birko.Data.Repositories;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.Stores;
using Birko.Data.Stores;
using Birko.Configuration;

namespace Birko.Data.SQL.Repositories
{
    /// <summary>
    /// Async database repository for SQL-based storage.
    /// Works with wrapped stores (e.g., tenant wrappers).
    /// </summary>
    /// <typeparam name="TConnector">The SQL connector type (e.g. MSSqlConnector, SqLiteConnector).</typeparam>
    /// <typeparam name="TViewModel">The type of view model.</typeparam>
    /// <typeparam name="TModel">The type of data model.</typeparam>
    /// <remarks>
    /// This must be generic over <typeparamref name="TConnector"/> (mirroring the sync
    /// <c>DataBaseRepository&lt;TConnector, TViewModel, TModel&gt;</c>): C# generics are invariant, so a
    /// concrete store such as <c>AsyncDataBaseBulkStore&lt;SqLiteConnector, TModel&gt;</c> is NOT an
    /// <c>AsyncDataBaseBulkStore&lt;AbstractConnector, TModel&gt;</c>. Hard-coding <c>AbstractConnector</c>
    /// made the type-check reject every real store (constructor threw) and the store accessor always
    /// return null (CR-C17).
    /// </remarks>
    public abstract class AsyncDataBaseRepository<TConnector, TViewModel, TModel> : Data.Repositories.AbstractAsyncBulkViewModelRepository<TViewModel, TModel>
        where TConnector : SQL.Connectors.AbstractConnector
        where TModel : Data.Models.AbstractModel
        where TViewModel : Data.Models.ILoadable<TModel>
    {
        /// <summary>
        /// Gets the database store from the (potentially wrapped) store.
        /// The backend store past every decorator (tenant, soft delete, localization, audit): for native features only, never
        /// a portable read or write (TASK-125; see <c>StoreExtensions.GetUnwrappedStore</c>).
        /// </summary>
        public AsyncDataBaseBulkStore<TConnector, TModel>? DataBaseStore =>
            Store?.GetUnwrappedStore<TModel, Stores.AsyncDataBaseBulkStore<TConnector, TModel>>();

        /// <summary>
        /// Gets the database connector from the (potentially wrapped) store.
        /// </summary>
        public TConnector? Connector => DataBaseStore?.Connector;

        /// <summary>
        /// Initializes a new instance with a default <see cref="AsyncDataBaseBulkStore{TConnector, TModel}"/>.
        /// </summary>
        public AsyncDataBaseRepository()
            : this(new AsyncDataBaseBulkStore<TConnector, TModel>())
        {
        }

        /// <summary>
        /// Initializes a new instance with dependency injection support.
        /// </summary>
        /// <param name="store">The async database bulk store to use (optional). Can be wrapped (e.g., by tenant wrappers).</param>
        public AsyncDataBaseRepository(Data.Stores.IAsyncBulkStore<TModel>? store)
            : base(null)
        {
            if (store != null && !store.IsStoreOfType<TModel, Stores.AsyncDataBaseBulkStore<TConnector, TModel>>())
            {
                throw new ArgumentException(
                    "Store must be of type AsyncDataBaseBulkStore<TConnector, TModel> or a wrapper around it (e.g., AsyncTenantBulkStoreWrapper).",
                    nameof(store));
            }
            // Set the store after validation. A null store leaves the repository without one, and every write then refuses with
            // InvalidOperationException (NoStore); nothing creates a default (SH-L197 corrected this comment).
            if (store != null)
            {
                Store = store;
            }
        }

        /// <summary>
        /// Registers an init hook on the underlying store, for parity with the sync
        /// <c>DataBaseRepository.AddOnInit</c> (CR-L199). Works through wrappers via the unwrapping store.
        /// </summary>
        public virtual void AddOnInit(SQL.Connectors.InitConnector? onInit)
        {
            if (onInit != null)
            {
                DataBaseStore?.AddOnInit(onInit);
            }
        }

        /// <summary>
        /// Removes an init hook from the underlying store (parity with the sync repository, CR-L199).
        /// </summary>
        public virtual void RemoveOnInit(SQL.Connectors.InitConnector? onInit)
        {
            if (onInit != null)
            {
                DataBaseStore?.RemoveOnInit(onInit);
            }
        }
    }
}
