using Birko.Data.Views;

namespace Birko.Data.ElasticSearch.Views;

/// <summary>
/// Single source of truth for the ElasticSearch index a view resolves to, shared by
/// <see cref="ElasticSearchViewStore{TView}"/> and <see cref="ElasticSearchViewManager"/>
/// (CR-M091: the store used <c>definition.Name</c> only in Persistent mode while the manager used it
/// whenever present, so for a named Auto-mode view the manager ensured/checked one index while the
/// store queried another).
/// </summary>
internal static class ElasticSearchViewIndexResolver
{
    /// <summary>
    /// For Persistent mode with a name, the view has its own destination index named after it.
    /// For OnTheFly/Auto, the view is computed over the primary source's own index: the index the store with
    /// <paramref name="source"/> keeps it in (TASK-1036, <see cref="Stores.Settings.IndexNameFor"/>), or, without
    /// settings, the bare storage name, which only an index written outside a Birko store has.
    /// </summary>
    public static string Resolve(ViewDefinition definition, Stores.Settings? source = null)
    {
        if (definition.QueryMode == ViewQueryMode.Persistent && !string.IsNullOrEmpty(definition.Name))
        {
            return definition.Name!.ToLowerInvariant();
        }

        return source != null
            ? source.IndexNameFor(definition.PrimarySource)                                       // TASK-1036
            : Birko.Data.Models.StorageName.Of(definition.PrimarySource).ToLowerInvariant();   // TASK-1024
    }
}
