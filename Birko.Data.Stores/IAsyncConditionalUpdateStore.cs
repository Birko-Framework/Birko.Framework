using System;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;

namespace Birko.Data.Stores
{
    /// <summary>
    /// A store that can update one entity only while it still matches a condition, deciding at the moment of writing — a
    /// compare-and-set, the shape of a one-time claim (redeem a code, revoke a token, take a job).
    /// </summary>
    /// <remarks>
    /// TASK-1013. Implemented where the backend can make the decision atomic: the SQL stores (an <c>UPDATE … WHERE</c>
    /// on the id and the condition), MongoDB (a replace filtered the same way), RavenDB, Cosmos DB and Elasticsearch
    /// (optimistic concurrency on the document's version) and InMemory. The JSON and XML stores do not implement it: they
    /// cannot decide at once across processes, and a racy claim is worse than none.
    /// <para>
    /// The condition is an expression because a backend that decides on the server must translate it; one it cannot
    /// translate is refused, never evaluated in memory instead.
    /// </para>
    /// </remarks>
    /// <typeparam name="T">The entity type.</typeparam>
    public interface IAsyncConditionalUpdateStore<T> where T : Models.AbstractModel
    {
        /// <summary>
        /// Reads the entity stored under <paramref name="guid"/>; when <paramref name="condition"/> holds for it, applies
        /// <paramref name="update"/> and writes it — only if the stored entity still matches <paramref name="condition"/>
        /// when the write happens. Of concurrent callers whose update makes the condition false (a claim), exactly one
        /// gets the entity back and the others <c>null</c>.
        /// </summary>
        /// <param name="guid">The entity's id. <see cref="Guid.Empty"/> answers <c>null</c>.</param>
        /// <param name="condition">What the stored entity must satisfy, both when read and when written.</param>
        /// <param name="update">The change, applied to the read entity; it must not change the entity's id.</param>
        /// <param name="ct">A cancellation token.</param>
        /// <returns>The entity as written, or <c>null</c> when it is missing or does not (or no longer) match.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="condition"/> or <paramref name="update"/> is null.</exception>
        /// <exception cref="InvalidOperationException">
        /// Called inside a unit of work whose writes the backend applies only at commit (RavenDB's session, Cosmos DB's
        /// transactional batch) without <see cref="DeferredDecision.Allow"/>: it cannot decide at once there. Allowed, the
        /// condition is asked now and the write enforced at the commit (TASK-1096), where "exactly one caller gets the entity"
        /// becomes "at most one commit succeeds". A SQL transaction and a MongoDB session decide it in the statement itself.
        /// </exception>
        Task<T?> UpdateIfAsync(Guid guid, Expression<Func<T, bool>> condition, Action<T> update, CancellationToken ct = default);
    }

    /// <summary>
    /// TASK-1096 (the user's decision; refusing by default came from its merge gate): lets the conditional updates in the
    /// current flow be <b>decided now and enforced at the commit</b> of a unit of work that writes only then (RavenDB's
    /// session, Cosmos DB's transactional batch). Without it those stores refuse a conditional update there
    /// (<see cref="InvalidOperationException"/>), as before: a single-winner claim — a code redemption, a job claim — whose
    /// caller acts on the win at once must never "win" before anything is stored. A caller that only needs its own write
    /// protected (the workflow store's versioned save) opts in. What enforces it at commit: Cosmos DB the item's ETag (any
    /// write in between fails the batch); a plain RavenDB session the change vector; a cluster-wide RavenDB unit of work only
    /// its atomic guard — a plain write in between is overwritten (measured; the user's "guarded partly").
    /// </summary>
    /// <example><code>using var deferred = DeferredDecision.Allow();</code></example>
    public static class DeferredDecision
    {
        private static readonly System.Threading.AsyncLocal<bool> Allowed = new();

        /// <summary>Whether the current flow's conditional updates may be decided now and enforced at a later commit.</summary>
        public static bool IsAllowed => Allowed.Value;

        /// <summary>Allows it until the returned scope is disposed (then the previous value is restored).</summary>
        public static IDisposable Allow()
        {
            var previous = Allowed.Value;
            Allowed.Value = true;
            return new Scope(previous);
        }

        private sealed class Scope(bool previous) : IDisposable
        {
            private bool _disposed;

            public void Dispose()
            {
                if (_disposed) return;
                _disposed = true;
                Allowed.Value = previous;
            }
        }
    }
}
