using System;
using System.Reflection;

namespace Birko.Data.Models
{
    /// <summary>
    /// The one producer of TASK-313's rule: a layer above a store never writes to an object the store returned, it writes to
    /// a detached copy. Used by the localization decorator and both ViewModel repository trees (TASK-452).
    /// </summary>
    public static class StoreOwned
    {
        /// <remarks>
        /// <c>Object.MemberwiseClone</c> by reflection, rather than a property-wise copy: a copy over public writable
        /// properties silently drops anything with no public setter, handing the caller a partially populated entity
        /// (CLAUDE.md § SH-H037, "a mapper that cannot express something refuses; it never drops it quietly"). A memberwise
        /// clone copies every field, public and private. <c>AbstractModel.CopyTo(null)</c> returns <c>this</c>, and an
        /// un-overridden <c>CopyTo(new T())</c> copies only <c>Guid</c>, so neither is an alternative.
        /// </remarks>
        private static readonly MethodInfo? MemberwiseCloneMethod =
            typeof(object).GetMethod("MemberwiseClone", BindingFlags.NonPublic | BindingFlags.Instance);

        /// <summary>
        /// A faithful shallow copy of <paramref name="entity"/>, so the caller can change it without changing the instance a
        /// store (or a caching decorator) still holds.
        /// </summary>
        /// <remarks>
        /// <para>
        /// <b>Why a copy at all.</b> <c>Birko.Data.InMemory</c>'s <c>ReadCore</c> returns the instance held in its dictionary,
        /// and a caching decorator returns the cached reference. Nothing in <c>IStore&lt;T&gt;</c> promises a detached read,
        /// so writing to what a read returned can change store state before, and independently of, any write call.
        /// </para>
        /// <para>
        /// <b>Shallow on purpose.</b> A mutable reference-typed member is shared with the original, which is what the caller
        /// received before the copy existed, so the copy never makes things worse.
        /// </para>
        /// </remarks>
        public static T Detach<T>(T entity) where T : class
        {
            ArgumentNullException.ThrowIfNull(entity);

            // Defensive, not witnessed: Object.MemberwiseClone is guaranteed by the BCL, so this branch is unreachable on any
            // supported runtime. It throws rather than returning the live instance, because the quiet alternative is the store
            // corruption this method exists to prevent.
            if (MemberwiseCloneMethod == null)
            {
                throw new InvalidOperationException(
                    "Object.MemberwiseClone could not be resolved, so an entity cannot be detached from the instance its store "
                    + "returned. Returning the live instance would let the caller's changes write to store state (SH-H016).");
            }

            return (T)MemberwiseCloneMethod.Invoke(entity, null)!;
        }
    }
}
