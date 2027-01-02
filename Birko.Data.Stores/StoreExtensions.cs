using System;
using System.Linq;

namespace Birko.Data.Stores
{
    /// <summary>
    /// Extension methods for working with stores and wrappers.
    /// </summary>
    public static class StoreExtensions
    {
        /// <summary>
        /// Recursively unwraps a store to get the innermost non-wrapped store.
        /// </summary>
        /// <param name="store">The store to unwrap.</param>
        /// <returns>The innermost non-wrapped store, or the original store if it's not a wrapper.</returns>
        /// <remarks>
        /// <b>It drops every decorator.</b> A store behind tenant scope, soft delete, localization, audit or timestamps is
        /// returned without them. That is what it is for: reaching the backend's native features (native queries, indexes,
        /// sessions, bulk APIs) that a portable store cannot express, which is what the repositories' <c>XStore</c> /
        /// <c>Connector</c> properties do. It is never for a portable read or write: through it, a read returns every
        /// tenant's rows and soft-deleted ones, and a write skips the stamps (TASK-125, an ordered read that leaked across
        /// tenants this way). Read and write through the decorated store.
        /// </remarks>
        public static object? GetUnwrappedStore(this object? store)
        {
            if (store == null)
            {
                return null;
            }

            var current = store;
            // TASK-714: a wrapper chain that leads back to itself looped forever.
            var seen = new System.Collections.Generic.HashSet<object>(ReferenceEqualityComparer.Instance) { current };
            while (current is IStoreWrapper wrapper)
            {
                var inner = wrapper.GetInnerStore();
                if (inner == null)
                {
                    break;
                }
                if (!seen.Add(inner))
                {
                    throw new InvalidOperationException($"The store wrapper chain from {store.GetType().Name} leads back to {inner.GetType().Name}.");
                }
                current = inner;
            }
            return current;
        }

        /// <summary>
        /// Recursively unwraps a store to get the innermost non-wrapped store of a specific type.
        /// </summary>
        /// <typeparam name="T">The entity type.</typeparam>
        /// <typeparam name="TStore">The expected store type.</typeparam>
        /// <param name="store">The store to unwrap.</param>
        /// <returns>The innermost store of the specified type, or null if not found.</returns>
        /// <remarks>
        /// <b>It drops every decorator.</b> A store behind tenant scope, soft delete, localization, audit or timestamps is
        /// returned without them. That is what it is for: reaching the backend's native features (native queries, indexes,
        /// sessions, bulk APIs) that a portable store cannot express, which is what the repositories' <c>XStore</c> /
        /// <c>Connector</c> properties do. It is never for a portable read or write: through it, a read returns every
        /// tenant's rows and soft-deleted ones, and a write skips the stamps (TASK-125, an ordered read that leaked across
        /// tenants this way). Read and write through the decorated store.
        /// </remarks>
        public static TStore? GetUnwrappedStore<T, TStore>(this IStore<T>? store)
            where T : Models.AbstractModel
            where TStore : class
        {
            if (store == null)
            {
                return null;
            }

            return FindLayer<TStore>(store);
        }

        /// <summary>
        /// Checks if a store (or its inner wrapped store) is of the expected type.
        /// </summary>
        /// <typeparam name="T">The entity type.</typeparam>
        /// <typeparam name="TStore">The expected store type.</typeparam>
        /// <param name="store">The store to check.</param>
        /// <returns>True if the store or its inner store is of the expected type.</returns>
        public static bool IsStoreOfType<T, TStore>(this IStore<T>? store)
            where T : Models.AbstractModel
            where TStore : class
        {
            if (store == null)
            {
                return false;
            }

            return IsOrWraps<TStore>(store);
        }

        /// <summary>
        /// Recursively unwraps an async store to get the innermost non-wrapped store of a specific type.
        /// </summary>
        /// <typeparam name="T">The entity type.</typeparam>
        /// <typeparam name="TStore">The expected store type.</typeparam>
        /// <param name="store">The async store to unwrap.</param>
        /// <returns>The innermost store of the specified type, or null if not found.</returns>
        /// <remarks>
        /// <b>It drops every decorator.</b> A store behind tenant scope, soft delete, localization, audit or timestamps is
        /// returned without them. That is what it is for: reaching the backend's native features (native queries, indexes,
        /// sessions, bulk APIs) that a portable store cannot express, which is what the repositories' <c>XStore</c> /
        /// <c>Connector</c> properties do. It is never for a portable read or write: through it, a read returns every
        /// tenant's rows and soft-deleted ones, and a write skips the stamps (TASK-125, an ordered read that leaked across
        /// tenants this way). Read and write through the decorated store.
        /// </remarks>
        public static TStore? GetUnwrappedStore<T, TStore>(this IAsyncStore<T>? store)
            where T : Models.AbstractModel
            where TStore : class
        {
            if (store == null)
            {
                return null;
            }

            return FindLayer<TStore>(store);
        }

        /// <summary>
        /// Checks if an async store (or its inner wrapped store) is of the expected type.
        /// </summary>
        /// <typeparam name="T">The entity type.</typeparam>
        /// <typeparam name="TStore">The expected store type.</typeparam>
        /// <param name="store">The async store to check.</param>
        /// <returns>True if the store or its inner store is of the expected type.</returns>
        public static bool IsStoreOfType<T, TStore>(this IAsyncStore<T>? store)
            where T : Models.AbstractModel
            where TStore : class
        {
            if (store == null)
            {
                return false;
            }

            return IsOrWraps<TStore>(store);
        }

        /// <summary>
        /// Checks if a bulk store (or its inner wrapped store) is of the expected type.
        /// </summary>
        /// <typeparam name="T">The entity type.</typeparam>
        /// <typeparam name="TStore">The expected store type.</typeparam>
        /// <param name="store">The bulk store to check.</param>
        /// <returns>True if the store or its inner store is of the expected type.</returns>
        public static bool IsStoreOfType<T, TStore>(this IBulkStore<T>? store)
            where T : Models.AbstractModel
            where TStore : class
        {
            if (store == null)
            {
                return false;
            }

            return IsOrWraps<TStore>(store);
        }

        /// <summary>
        /// Checks if an async bulk store (or its inner wrapped store) is of the expected type.
        /// </summary>
        /// <typeparam name="T">The entity type.</typeparam>
        /// <typeparam name="TStore">The expected store type.</typeparam>
        /// <param name="store">The async bulk store to check.</param>
        /// <returns>True if the store or its inner store is of the expected type.</returns>
        public static bool IsStoreOfType<T, TStore>(this IAsyncBulkStore<T>? store)
            where T : Models.AbstractModel
            where TStore : class
        {
            if (store == null)
            {
                return false;
            }

            return IsOrWraps<TStore>(store);
        }

        /// <summary>
        /// The store itself, or the innermost store of its wrapper chain, is a <typeparamref name="TStore"/> — the
        /// store a backend repository then reaches through <see cref="GetUnwrappedStore(object?)"/>.
        /// </summary>
        /// <remarks>
        /// SH-M302: this used to ask the first wrapper for its <i>immediate</i> inner store
        /// (<see cref="IStoreWrapper{T}.GetInnerStoreAs{TStore}"/>, one level by contract) and return that answer,
        /// so on a chain of two wrappers — what <c>StoreWrapperBuilder</c> builds — the inner was another wrapper
        /// and every backend repository's constructor rejected a correctly composed store.
        /// </remarks>
        private static bool IsOrWraps<TStore>(object store)
            where TStore : class
            => FindLayer<TStore>(store) != null;

        /// <summary>
        /// SH-L285: the outermost layer of the chain that is a <typeparamref name="TStore"/>: the store itself, a decorator
        /// beneath it, or the innermost store. <c>GetUnwrappedStore&lt;T, TStore&gt;</c> and <c>IsStoreOfType</c> both answer
        /// from it, so they agree; before, the first looked only at the innermost store and the second also at the outer one,
        /// and neither found a decorator in the middle. For a backend type the innermost store is the only match, as before.
        /// </summary>
        private static TStore? FindLayer<TStore>(object store)
            where TStore : class
        {
            var seen = new System.Collections.Generic.HashSet<object>(ReferenceEqualityComparer.Instance);
            object? current = store;
            while (current != null && seen.Add(current))
            {
                if (current is TStore found) return found;
                current = (current as IStoreWrapper)?.GetInnerStore();
            }
            if (current != null)
            {
                throw new InvalidOperationException($"The store wrapper chain from {store.GetType().Name} leads back to {current.GetType().Name}.");
            }
            return null;
        }
    }
}
