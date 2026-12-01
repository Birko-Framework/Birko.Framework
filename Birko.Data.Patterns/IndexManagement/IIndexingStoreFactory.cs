using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Birko.Data.Patterns.IndexManagement
{
    /// <summary>
    /// A store factory that can create indexes on a model type's storage (TASK-1023): the table, collection or container
    /// its stores use, which the factory resolves itself. Check for it (<c>factory is IIndexingStoreFactory</c>); a
    /// backend without it either indexes every field already (Cosmos DB, Elasticsearch) or has nothing to index
    /// (InMemory, JSON, XML).
    /// </summary>
    /// <remarks>
    /// Implemented by the SQL providers' factories and MongoDB's. The storage must exist: initialise the type's store first
    /// (<c>InitAsync</c>), which creates a SQL table; MongoDB creates the collection with its first index.
    /// </remarks>
    public interface IIndexingStoreFactory
    {
        /// <summary>
        /// Creates each of <paramref name="indexes"/> on <paramref name="modelType"/>'s storage unless an index of that name
        /// is already there. One index at a time: one that cannot be built (a unique index over duplicate rows) does not
        /// stop the others, and is returned instead of thrown, so a caller can degrade and report (rule 49).
        /// </summary>
        /// <returns>The indexes that could not be created; empty when all are there.</returns>
        Task<IReadOnlyList<IndexEnsureFailure>> EnsureIndexesAsync(
            Type modelType, IReadOnlyList<IndexDefinition> indexes, CancellationToken ct = default);
    }

    /// <summary>An index <see cref="IIndexingStoreFactory.EnsureIndexesAsync"/> could not create.</summary>
    public sealed class IndexEnsureFailure
    {
        public IndexEnsureFailure(Type modelType, string indexName, string scope, Exception error)
        {
            ModelType = modelType ?? throw new ArgumentNullException(nameof(modelType));
            IndexName = indexName;
            Scope = scope;
            Error = error ?? throw new ArgumentNullException(nameof(error));
        }

        /// <summary>The model whose storage the index was for.</summary>
        public Type ModelType { get; }

        /// <summary>The index's name.</summary>
        public string IndexName { get; }

        /// <summary>The table or collection it was created on.</summary>
        public string Scope { get; }

        /// <summary>Why it failed.</summary>
        public Exception Error { get; }

        public override string ToString() => $"index '{IndexName}' on '{Scope}' ({ModelType.Name}): {Error.Message}";
    }
}
