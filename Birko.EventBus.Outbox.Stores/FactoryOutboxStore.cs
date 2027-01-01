using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Birko.Data.Stores;
using Birko.EventBus.Outbox.Stores.Models;

namespace Birko.EventBus.Outbox.Stores
{
    /// <summary>
    /// The outbox over a backend's <see cref="IStoreFactory"/> (TASK-1043): entries survive a restart, and processors
    /// polling one outbox never both publish an entry. Replaces <c>Birko.EventBus.Outbox.SQL</c>; a <c>__Outbox</c> table
    /// that package wrote reads as it is.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Which backends.</b> <see cref="OutboxStoreBackends.Require"/> decides at construction: one without a
    /// compare-and-set is refused, and one where the outbox write cannot share the business write's transaction needs
    /// <c>allowNonTransactional</c>. Write the event in the business write's unit of work (the same factory's backend and
    /// database) for the outbox promise to hold.
    /// </para>
    /// <para>
    /// <b>Claimed, not just read.</b> <see cref="GetPendingAsync(int, int, CancellationToken)"/> marks each entry with a
    /// token before handing it over, through the backend's compare-and-set, so two processors never get the same entry.
    /// A claim is a lease: an entry held in <c>Publishing</c> longer than the claim timeout is offered again, at most to
    /// one processor, and abandoned once the attempt budget is spent. A mark applies only while the claim it carries is
    /// current, so a slow processor whose entry was reclaimed cannot overwrite the new holder (TASK-451, TASK-710).
    /// </para>
    /// <para>
    /// ⚠ <b>Delivery is at-least-once.</b> An entry can be published and then fail to be marked, and a crash in that
    /// window republishes it. Handlers must tolerate a repeat.
    /// </para>
    /// </remarks>
    public class FactoryOutboxStore : IOutboxStore
    {
        private readonly IAsyncBulkStore<OutboxEntryModel> _store;
        private readonly IAsyncConditionalUpdateStore<OutboxEntryModel> _conditional;
        private readonly TimeSpan _claimTimeout;
        private readonly int _maxAttempts;

        /// <summary>Creates the outbox store on <paramref name="factory"/>'s backend.</summary>
        /// <param name="factory">The backend, normally the one the business data is on.</param>
        /// <param name="allowNonTransactional">Accept a backend where the outbox write cannot share the business write's
        /// transaction (Cosmos DB, Elasticsearch, InMemory).</param>
        /// <param name="claimTimeout">How long an entry may stay in <c>Publishing</c> before it is offered again; 5 minutes
        /// when null. A handler that runs longer has its entry republished.</param>
        /// <param name="maxAttempts">The attempt cap for <see cref="GetPendingAsync(int, CancellationToken)"/>; the
        /// processor passes <c>OutboxOptions.MaxAttempts</c> instead.</param>
        /// <exception cref="ArgumentException">The backend cannot hold the outbox (<see cref="OutboxStoreBackends"/>).</exception>
        public FactoryOutboxStore(IStoreFactory factory, bool allowNonTransactional = false, TimeSpan? claimTimeout = null, int maxAttempts = 5)
        {
            _conditional = OutboxStoreBackends.Require(factory, allowNonTransactional);
            _store = (IAsyncBulkStore<OutboxEntryModel>)_conditional;
            _claimTimeout = claimTimeout ?? TimeSpan.FromMinutes(5);
            _maxAttempts = maxAttempts;
        }

        /// <summary>
        /// Applies <paramref name="update"/> to the entry when <paramref name="condition"/> still holds, atomically; null
        /// when it did not. Every claim and mark goes through here.
        /// </summary>
        protected virtual Task<OutboxEntryModel?> UpdateIfAsync(
            Guid id, Expression<Func<OutboxEntryModel, bool>> condition, Action<OutboxEntryModel> update, CancellationToken ct)
            => _conditional.UpdateIfAsync(id, condition, update, ct);

        public async Task SaveAsync(OutboxEntry entry, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(entry);
            await _store.CreateAsync(OutboxEntryModel.FromEntry(entry), ct: cancellationToken).ConfigureAwait(false);
            await RefreshAsync(cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// TASK-1174: initialises the store's table now. Outside a transaction the store remembers it, so a later
        /// <see cref="SaveAsync"/> inside a unit of work runs no schema check; inside one it is honoured and not remembered
        /// (rule 7).
        /// </summary>
        public Task EnsureSchemaAsync(CancellationToken cancellationToken = default) => _store.InitAsync(cancellationToken);

        /// <summary>TASK-1174: every entry in one bulk create, which joins the caller's transaction and rolls back with it.</summary>
        public async Task SaveManyAsync(IEnumerable<OutboxEntry> entries, CancellationToken cancellationToken = default)
        {
            var batch = OutboxBatch.Require(entries);
            if (batch.Count == 0) return;
            await _store.CreateAsync(batch.Select(OutboxEntryModel.FromEntry).ToList(), ct: cancellationToken).ConfigureAwait(false);
            await RefreshAsync(cancellationToken).ConfigureAwait(false);
        }

        /// <summary>Claims a batch with the attempt cap this store was constructed with.</summary>
        public Task<IReadOnlyList<OutboxEntry>> GetPendingAsync(int batchSize, CancellationToken cancellationToken = default)
            => GetPendingAsync(batchSize, _maxAttempts, cancellationToken);

        public async Task<IReadOnlyList<OutboxEntry>> GetPendingAsync(int batchSize, int maxAttempts, CancellationToken cancellationToken = default)
        {
            if (batchSize <= 0) return Array.Empty<OutboxEntry>();

            var pending = (int)OutboxStatus.Pending;
            var publishing = (int)OutboxStatus.Publishing;
            var now = DateTime.UtcNow;
            var staleBefore = now - _claimTimeout;

            var candidates = await _store.ReadAsync(
                filter: e => e.Status == pending || (e.Status == publishing && e.ClaimedAt != null && e.ClaimedAt < staleBefore),
                orderBy: OrderBy<OutboxEntryModel>.By(e => e.CreatedAt),
                limit: batchSize,
                ct: cancellationToken).ConfigureAwait(false);

            var claimed = new List<OutboxEntry>();
            foreach (var candidate in candidates ?? Enumerable.Empty<OutboxEntryModel>())
            {
                if (candidate.Guid is not Guid id) continue;
                var reclaiming = candidate.Status == publishing;
                var seenAttempts = candidate.Attempts;

                // The entry must still be as it was read. A reclaim writes Publishing over Publishing, so "still stale" is
                // what lets one reclaim win; a pending claim also needs the attempts it read, or a claim made after an
                // attempt in between winds the count back (TASK-710).
                Expression<Func<OutboxEntryModel, bool>> stillEligible = reclaiming
                    ? e => e.Status == publishing && e.ClaimedAt != null && e.ClaimedAt < staleBefore
                    : e => e.Status == pending && e.Attempts == seenAttempts;

                if (reclaiming && seenAttempts + 1 >= maxAttempts)
                {
                    // An entry whose publish kills the processor every time would be handed round forever (TASK-451).
                    await UpdateIfAsync(id, stillEligible, e =>
                    {
                        e.Status = (int)OutboxStatus.Failed;
                        e.Attempts = seenAttempts + 1;
                        e.ClaimToken = null;
                        e.ClaimedAt = null;
                        e.LastError = $"Abandoned: held in Publishing for longer than {_claimTimeout} after {seenAttempts + 1} "
                            + "attempt(s), and the attempt budget is spent.";
                    }, cancellationToken).ConfigureAwait(false);
                    continue;
                }

                var token = Guid.NewGuid();
                var won = await UpdateIfAsync(id, stillEligible, e =>
                {
                    e.Status = publishing;
                    e.ClaimToken = token;
                    e.ClaimedAt = now;
                    // A redelivery is counted, or the attempt budget could never run out.
                    e.Attempts = reclaiming ? seenAttempts + 1 : seenAttempts;
                }, cancellationToken).ConfigureAwait(false);

                if (won != null && won.ClaimToken == token) claimed.Add(won.ToEntry());
            }

            await RefreshAsync(cancellationToken).ConfigureAwait(false);
            return claimed;
        }

        public async Task MarkPublishedAsync(OutboxEntry entry, CancellationToken cancellationToken = default)
        {
            var (id, token) = Claim(entry);
            var publishing = (int)OutboxStatus.Publishing;

            await UpdateIfAsync(id, e => e.Status == publishing && e.ClaimToken == token, e =>
            {
                e.Status = (int)OutboxStatus.Published;
                e.PublishedAt = DateTime.UtcNow;
                e.ClaimToken = null;
            }, cancellationToken).ConfigureAwait(false);
            await RefreshAsync(cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Records a failed publish: below <paramref name="maxAttempts"/> the entry returns to <c>Pending</c>; at the cap it
        /// becomes <c>Failed</c> and is not retried, so a handler that always throws surfaces instead of retrying forever.
        /// </summary>
        public async Task MarkFailedAsync(OutboxEntry entry, string error, int maxAttempts, CancellationToken cancellationToken = default)
        {
            var (id, token) = Claim(entry);
            var publishing = (int)OutboxStatus.Publishing;

            await UpdateIfAsync(id, e => e.Status == publishing && e.ClaimToken == token, e =>
            {
                e.Attempts += 1;
                e.LastError = error?.Length > 2000 ? error[..2000] : error;
                e.ClaimToken = null;
                e.ClaimedAt = null;
                e.Status = e.Attempts >= maxAttempts ? (int)OutboxStatus.Failed : (int)OutboxStatus.Pending;
            }, cancellationToken).ConfigureAwait(false);
            await RefreshAsync(cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Deletes settled entries created before <paramref name="cutoffDate"/>. <c>Pending</c> and <c>Publishing</c> entries
        /// are never removed: an unpublished event is what the outbox protects, most of all when it is old.
        /// </summary>
        public async Task CleanupAsync(DateTime cutoffDate, CancellationToken cancellationToken = default)
        {
            var published = (int)OutboxStatus.Published;
            var failed = (int)OutboxStatus.Failed;

            await _store.DeleteAsync(
                filter: e => e.CreatedAt < cutoffDate && (e.Status == published || e.Status == failed),
                ct: cancellationToken).ConfigureAwait(false);
            await RefreshAsync(cancellationToken).ConfigureAwait(false);
        }

        private Task RefreshAsync(CancellationToken ct)
            => _store is IAsyncRefreshableStore refreshable ? refreshable.RefreshAsync(ct) : Task.CompletedTask;

        private static (Guid Id, Guid Token) Claim(OutboxEntry entry)
        {
            ArgumentNullException.ThrowIfNull(entry);
            if (entry.ClaimToken is not Guid token)
                throw new ArgumentException("The entry carries no claim token: only an entry GetPendingAsync handed out can be marked.", nameof(entry));
            return (entry.Guid, token);
        }
    }
}
