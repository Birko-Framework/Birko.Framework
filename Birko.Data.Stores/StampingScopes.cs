using System;
using System.Threading;

namespace Birko.Data.Stores
{
    /// <summary>
    /// TASK-187, SH-L308 (the user's decision, 2026-12-30): an ambient scope in which the Audit decorators keep a
    /// <c>CreatedBy</c> / <c>UpdatedBy</c> the caller set, so a background job, a migration or seeding can stamp a system
    /// principal. A value left null is stamped with the current user as always. Outside the scope the decorators always stamp
    /// the current user, so an anonymous write cannot choose its own <c>CreatedBy</c>; that is why this is opt-in and never
    /// inferred from "nobody is authenticated".
    /// </summary>
    /// <remarks>Follows the async flow it was begun in (an <see cref="AsyncLocal{T}"/>), as <see cref="AuditSuppression"/> does.</remarks>
    public static class AuditPrincipalScope
    {
        private static readonly AsyncLocal<int> Depth = new();

        public static bool IsActive => Depth.Value > 0;

        public static IDisposable Begin() => new DepthScope(Depth);

        /// <summary>The value the decorator writes: the caller's inside the scope when they set one, otherwise the current user.</summary>
        public static Guid? Resolve(Guid? callerValue, Guid? currentUser) => IsActive && callerValue != null ? callerValue : currentUser;
    }

    /// <summary>
    /// TASK-187, SH-L309 (the user's decision, 2026-12-30): an ambient scope for imports, in which the Timestamp decorators keep
    /// the <c>CreatedAt</c> / <c>UpdatedAt</c> / <c>PrevUpdatedAt</c> a caller set on a <b>create</b>, so imported records keep the
    /// source system's times. A time left at its default is stamped as always. Distinct from <see cref="AuditSuppression"/>, which
    /// leaves updates unstamped and still stamps creates (TASK-677, the user's decision of 2026-11-28).
    /// </summary>
    public static class TimestampImportScope
    {
        private static readonly AsyncLocal<int> Depth = new();

        public static bool IsActive => Depth.Value > 0;

        public static IDisposable Begin() => new DepthScope(Depth);
    }

    internal sealed class DepthScope : IDisposable
    {
        private readonly AsyncLocal<int> _depth;
        private int _disposed;

        public DepthScope(AsyncLocal<int> depth)
        {
            _depth = depth;
            _depth.Value = _depth.Value + 1;
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 1) return;
            _depth.Value = Math.Max(0, _depth.Value - 1);
        }
    }
}
