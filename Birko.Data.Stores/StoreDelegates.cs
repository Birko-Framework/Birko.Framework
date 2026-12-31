using System;
using Birko.Data.Models;

namespace Birko.Data.Stores
{
    /// <summary>
    /// The one definition of what a store does with a <see cref="StoreDataDelegate{T}"/> (SH-M315, TASK-557).
    /// </summary>
    /// <remarks>
    /// <para>The delegate returns <typeparamref name="T"/>, but every call site used to discard the result and persist
    /// the object it passed in — so a delegate written in the functional style (return a modified copy) was silently
    /// ignored. A store now persists what the delegate returns; a <c>null</c> return keeps the original.</para>
    /// <para>Identity is assigned and checked before the delegate runs, so a replacement that carries no Guid of its
    /// own inherits the original's — otherwise an update would address a different entity and a create would mint a
    /// second id. A replacement that sets its own Guid keeps it.</para>
    /// </remarks>
    public static class StoreDelegates
    {
        /// <summary>Runs <paramref name="storeDelegate"/> on <paramref name="data"/> and returns what to persist.</summary>
        public static T Apply<T>(StoreDataDelegate<T>? storeDelegate, T data) where T : AbstractModel
        {
            if (storeDelegate == null)
            {
                return data;
            }
            var result = storeDelegate(data) ?? data;
            if (!ReferenceEquals(result, data) && (result.Guid == null || result.Guid == Guid.Empty))
            {
                result.Guid = data.Guid;
            }
            // TASK-714: a delegate may return a copy, never another entity. A SQL update built its WHERE from the original
            // and so rewrote the original row's key to the copy's; the in-memory store wrote the copy's row instead.
            if (data.Guid != null && result.Guid != data.Guid)
            {
                throw new InvalidOperationException(
                    $"The store delegate returned a {typeof(T).Name} with Guid {result.Guid}, not the entity's {data.Guid}. "
                    + "A delegate may change an entity or return a copy of it, but not its key.");
            }
            return result;
        }

        /// <summary>
        /// TASK-456: the entity's Guid after the store delegate ran, refused by name when the delegate cleared it. A delegate
        /// that returns another object gets the original Guid (<see cref="Apply{T}"/>), but one that clears the Guid on the
        /// same object leaves nothing to restore; the stores read <c>Guid.Value</c> there, a nullable warning and an unnamed
        /// <c>InvalidOperationException</c> ("Nullable object must have a value").
        /// </summary>
        public static Guid RequireIdentity<T>(T data) where T : AbstractModel
            => data.Guid is Guid id && id != Guid.Empty
                ? id
                : throw new InvalidOperationException(
                    $"The {typeof(T).Name} has no Guid after the store delegate ran; a store delegate must not clear the identity.");
    }
}
