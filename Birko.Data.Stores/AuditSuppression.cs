using System;
using System.Threading;

namespace Birko.Data.Stores
{
    /// <summary>
    /// TASK-677 — marks a property whose writes are not edits (a hit or view counter, a last-seen time, a job's progress).
    /// A filtered <see cref="PropertyUpdate{T}"/> whose assignments ALL touch such properties is not stamped by the Audit
    /// (<c>UpdatedBy</c>) and Timestamp (<c>UpdatedAt</c>) decorators; one that also sets an ordinary property is stamped as
    /// usual, and so is any entity update (it writes every column). The update itself, and the tenant and soft-delete
    /// decorators around it, run unchanged.
    /// </summary>
    /// <remarks>
    /// Found by Symbio TASK-814: an anonymous redirect hit, an <c>Increment</c> through the whole chain, overwrote "who
    /// last edited this redirect, and when" with "nobody, just now". Before, the only way past the stamp was to bypass the
    /// decorators, which also skipped tenant scoping and soft delete.
    /// </remarks>
    [AttributeUsage(AttributeTargets.Property, Inherited = true, AllowMultiple = false)]
    public sealed class NotAuditedFieldAttribute : Attribute
    {
    }

    /// <summary>
    /// TASK-677 — an ambient scope in which the Audit and Timestamp decorators stamp no update: entity updates, filtered
    /// <c>Action&lt;T&gt;</c> updates and filtered <see cref="PropertyUpdate{T}"/> updates leave <c>UpdatedBy</c>,
    /// <c>UpdatedAt</c> and <c>PrevUpdatedAt</c> as they are. Creates are still stamped. Tenant scoping and soft delete
    /// apply as always.
    /// </summary>
    /// <remarks>
    /// <para>The scope follows the async flow it was begun in (an <see cref="AsyncLocal{T}"/>): code awaited inside the
    /// <c>using</c> sees it, code after it does not. Scopes nest.</para>
    /// <para>⚠ It reaches every update inside it, an edit included, so keep it around the non-edit write only. For one
    /// write prefer <see cref="PropertyUpdate{T}.NotAnEdit"/>; for a column that is never an edit,
    /// <see cref="NotAuditedFieldAttribute"/>. All three were requested (the user, 2026-11-28).</para>
    /// </remarks>
    public static class AuditSuppression
    {
        private static readonly AsyncLocal<int> Depth = new();

        /// <summary>Whether the calling flow is inside a suppression scope.</summary>
        public static bool IsActive => Depth.Value > 0;

        /// <summary>Begins a scope; dispose it to end it (disposing twice ends it once).</summary>
        public static IDisposable Begin()
        {
            Depth.Value = Depth.Value + 1;
            return new Scope();
        }

        private sealed class Scope : IDisposable
        {
            private int _disposed;

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _disposed, 1) == 1) return;
                Depth.Value = Math.Max(0, Depth.Value - 1);
            }
        }
    }
}
