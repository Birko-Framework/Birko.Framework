using System;
using System.Collections.Generic;
using System.Linq;

namespace Birko.Data.ElasticSearch.Stores
{
    /// <summary>
    /// ElasticSearch-specific settings for store configuration.
    /// Extends the base <see cref="Birko.Configuration.Settings"/> with index configuration.
    /// </summary>
    public class Settings
        : Birko.Configuration.Settings
    {
        #region Properties

        /// <summary>
        /// Gets or sets the index-specific settings for different entity types.
        /// </summary>
        public IEnumerable<IndexSettings> IndexSettings { get; set; } = []; // TASK-183, SH-L260: never null

        /// <summary>
        /// The index a store with these settings keeps <paramref name="type"/>'s documents in: <c>{Name}_{IndexSettings
        /// name, else StorageName.Of(type)}</c>, sanitized. The store's own producer, public so a reader of the same data
        /// (an Elasticsearch view, TASK-1036) names the same index.
        /// </summary>
        /// <exception cref="InvalidOperationException"><see cref="Birko.Configuration.Settings.Name"/> is empty.</exception>
        public string IndexNameFor(Type type)
        {
            ArgumentNullException.ThrowIfNull(type);
            return ElasticSearchStoreHelper.ResolveIndexName(this, type);
        }

        /// <remarks>
        /// SH-M285 (TASK-164): the per-type index mapping decides which index a store reads and writes, so it is part of
        /// the identity. StoreLocator compares only simple values, not this collection, so without it two mappings on one
        /// cluster shared a cached store and one of them wrote into the other's indices.
        /// </remarks>
        public override string GetId()
        {
            if (IndexSettings is null) return base.GetId();
            var mapping = string.Join(",", IndexSettings
                .Where(i => i is not null)
                .Select(i => $"{i.TypeName}={i.Name}/{i.MaxResultWindow}/{i.MaxTermsCount}")
                .OrderBy(x => x, StringComparer.Ordinal));
            return $"{base.GetId()}:{mapping}";
        }

        /// <remarks>SH-M278 (TASK-164): the index mapping is copied with the rest; a copy used to keep only Location and
        /// Name, and every type then fell back to its own name as the index.</remarks>
        public override void LoadFrom(Birko.Configuration.Settings data)
        {
            base.LoadFrom(data);
            if (data is Settings elasticData)
            {
                IndexSettings = elasticData.IndexSettings;
            }
        }

        #endregion
    }

    /// <summary>
    /// Configuration settings for a specific ElasticSearch index.
    /// </summary>
    public class IndexSettings
    {
        #region Properties

        /// <summary>
        /// Gets or sets the full type name for the entity.
        /// Used to map CLR types to ElasticSearch indices.
        /// </summary>
        public string TypeName { get; set; } = string.Empty; // TASK-183, SH-L260

        /// <summary>
        /// Gets or sets the custom name for the index.
        /// If not specified, the type name will be used.
        /// </summary>
        public string Name { get; set; } = string.Empty; // TASK-183, SH-L260

        /// <summary>
        /// Gets or sets the maximum result window for the index.
        /// This controls the maximum value of <c>from + size</c> for searches.
        /// <c>null</c> (the default) uses the process-wide <see cref="Birko.Data.ElasticSearch.ElasticSearch.MaxResultWindow"/>
        /// (10,000); TASK-183, SH-L260: this said the property itself defaulted to 10,000.
        /// </summary>
        public int? MaxResultWindow { get; set; }

        /// <summary>
        /// Gets or sets the index's <c>index.max_terms_count</c>: the most terms one <c>terms</c> query may hold, past
        /// which a collection <c>Contains</c> is split (TASK-835). <c>null</c> uses the process-wide default,
        /// <see cref="Birko.Data.ElasticSearch.ElasticSearch.MaxTermsCount"/> (65,536). Declared, not read from the
        /// index (TASK-851). Must be at least 1.
        /// </summary>
        public int? MaxTermsCount { get; set; }

        #endregion
    }
}
