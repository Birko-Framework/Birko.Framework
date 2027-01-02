using Birko.Data.JSON.Stores;
using Birko.Data.Repositories;
using Birko.Data.Stores;
using System;

namespace Birko.Data.JSON.Repositories
{
    /// <summary>
    /// JSON repository with bulk operations support.
    /// Uses JsonStore which includes all bulk operations functionality.
    /// </summary>
    /// <typeparam name="TViewModel">The type of view model.</typeparam>
    /// <typeparam name="TModel">The type of data model.</typeparam>
    public abstract class JsonRepository<TViewModel, TModel> : AbstractBulkViewModelRepository<TViewModel, TModel>
        where TModel : Models.AbstractModel
        where TViewModel : Models.ILoadable<TModel>
    {
        #region Properties

        /// <summary>
        /// Gets the JSON store.
        /// The backend store past every decorator (tenant, soft delete, localization, audit): for native features only, never
        /// a portable read or write (TASK-125; see <c>StoreExtensions.GetUnwrappedStore</c>).
        /// </summary>
        public JsonStore<TModel>? JsonStore => Store?.GetUnwrappedStore<TModel, JsonStore<TModel>>();

        #endregion

        #region Constructors and Initialization

        /// <summary>
        /// Initializes a new instance with a JSON store.
        /// </summary>
        /// <param name="store">The JSON store to use. Can be wrapped (e.g., by tenant wrappers).</param>
        /// <exception cref="ArgumentException">Thrown when store is not a JsonStore or wrapper around it.</exception>
        public JsonRepository(IStore<TModel>? store)
                : base(null)
        {
            // CR-L246 (same-defect sweep, flagged on the XML.ViewModel sibling): base(null) is required —
            // the bulk base ctor takes IBulkStore<TModel>? but this ctor accepts any IStore (incl. a
            // tenant wrapper), so we validate then assign through the IStore-typed Store property. The
            // base never creates a default (the old comment was wrong); a null store leaves Store unset.
            Store = ValidateStore(store);
        }

        private static IStore<TModel>? ValidateStore(IStore<TModel>? store)
        {
            if (store != null && !store.IsStoreOfType<TModel, JsonStore<TModel>>())
            {
                throw new ArgumentException(
                    "Store must be of type JsonStore<TModel> or a wrapper around it (e.g., TenantStoreWrapper).",
                    nameof(store));
            }
            return store;
        }

        #endregion
    }
}
