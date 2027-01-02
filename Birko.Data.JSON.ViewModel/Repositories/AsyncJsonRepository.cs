using Birko.Data.JSON.Stores;
using Birko.Data.Stores;
using System;

namespace Birko.Data.JSON.Repositories
{
    /// <summary>
    /// Async JSON repository with bulk operations support for file-based storage.
    /// Uses AsyncJsonStore which includes all bulk operations functionality.
    /// </summary>
    /// <typeparam name="TViewModel">The type of view model.</typeparam>
    /// <typeparam name="TModel">The type of data model.</typeparam>
    public abstract class AsyncJsonRepository<TViewModel, TModel> : Birko.Data.Repositories.AbstractAsyncBulkViewModelRepository<TViewModel, TModel>
        where TModel : Data.Models.AbstractModel
        where TViewModel : Data.Models.ILoadable<TModel>
    {
        #region Properties

        /// <summary>
        /// Gets the async JSON store.
        /// The backend store past every decorator (tenant, soft delete, localization, audit): for native features only, never
        /// a portable read or write (TASK-125; see <c>StoreExtensions.GetUnwrappedStore</c>).
        /// </summary>
        public AsyncJsonStore<TModel>? JsonStore => Store?.GetUnwrappedStore<TModel, AsyncJsonStore<TModel>>();

        #endregion

        #region Constructors and Initialization

        /// <summary>
        /// Initializes a new instance with dependency injection support.
        /// </summary>
        /// <param name="store">The async JSON store to use. Can be wrapped (e.g., by tenant wrappers).</param>
        public AsyncJsonRepository(Birko.Data.Stores.IAsyncStore<TModel>? store)
            : base(ValidateStore(store))
        {
        }

        // CR-L246 (same-defect sweep, flagged on the XML.ViewModel sibling): validate before the base
        // assigns Store (the base just does Store = store; it never creates a default — the old
        // base(null) + conditional-assign dance plus its "creates default" comment were misleading).
        // A null store is allowed (leaves Store unset).
        private static Birko.Data.Stores.IAsyncStore<TModel>? ValidateStore(Birko.Data.Stores.IAsyncStore<TModel>? store)
        {
            if (store != null && !store.IsStoreOfType<TModel, AsyncJsonStore<TModel>>())
            {
                throw new ArgumentException(
                    "Store must be of type AsyncJsonStore<TModel> or a wrapper around it (e.g., AsyncTenantStoreWrapper).",
                    nameof(store));
            }
            return store;
        }

        #endregion
    }
}
