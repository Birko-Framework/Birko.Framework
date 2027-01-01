using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Birko.EventBus.Outbox
{
    /// <summary>
    /// Persistence store for outbox entries.
    /// Implement for your database (SQL, MongoDB, etc.) to enable transactional outbox.
    /// </summary>
    public interface IOutboxStore
    {
        /// <summary>
        /// Saves a new entry to the outbox.
        /// Should be called within the same transaction as the business data write.
        /// </summary>
        Task SaveAsync(OutboxEntry entry, CancellationToken cancellationToken = default);

        /// <summary>
        /// Claims a batch of pending entries for processing, ordered by CreatedAt, and returns them each
        /// carrying the <see cref="OutboxEntry.ClaimToken"/> they were claimed under. An entry held in
        /// <c>Publishing</c> past the store's claim timeout is reclaimed, and that counts as an attempt:
        /// at <paramref name="maxAttempts"/> it becomes <c>Failed</c> instead of being handed out again.
        /// </summary>
        /// <param name="batchSize">Maximum number of entries to return.</param>
        /// <param name="maxAttempts">The attempt cap, from <c>OutboxOptions.MaxAttempts</c> — the same one
        /// <see cref="MarkFailedAsync"/> is given, so a reclaim and a failure count against one budget (TASK-710).</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        Task<IReadOnlyList<OutboxEntry>> GetPendingAsync(int batchSize, int maxAttempts, CancellationToken cancellationToken = default);

        /// <summary>
        /// Marks a claimed entry as successfully published. Applies only while the claim
        /// <paramref name="entry"/> was handed out under is still current; once the entry was reclaimed
        /// by another processor, the mark is that processor's to make and this call changes nothing
        /// (TASK-710). Throws <see cref="ArgumentException"/> for an entry that carries no claim.
        /// </summary>
        Task MarkPublishedAsync(OutboxEntry entry, CancellationToken cancellationToken = default);

        /// <summary>
        /// Marks an entry as failed, incrementing attempts and recording the error. Once the entry's
        /// attempt count reaches <paramref name="maxAttempts"/> the store must transition it to
        /// <c>Failed</c> (stop retrying); otherwise it stays <c>Pending</c> for another attempt. The
        /// cap is passed in (from <c>OutboxOptions.MaxAttempts</c>) rather than hardcoded per store
        /// (CR-H115). Like <see cref="MarkPublishedAsync"/>, it applies only while the entry's claim is current.
        /// </summary>
        Task MarkFailedAsync(OutboxEntry entry, string error, int maxAttempts, CancellationToken cancellationToken = default);

        /// <summary>
        /// Deletes entries older than the given cutoff date that are Published or Failed.
        /// </summary>
        Task CleanupAsync(DateTime cutoffDate, CancellationToken cancellationToken = default);

        /// <summary>
        /// TASK-1174: makes sure the store's schema exists, so a later <see cref="SaveAsync"/> does not check it again. Call
        /// it before any transaction is open: a SQL store remembers an initialisation only when it ran outside a caller's
        /// transaction (rule 7), so a call inside one is honoured but not remembered. The default does nothing, for a store
        /// with no schema; a store that has one overrides it.
        /// </summary>
        Task EnsureSchemaAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        /// <summary>
        /// TASK-1174: saves several entries in one call, inside the caller's transaction like <see cref="SaveAsync"/>. An
        /// empty batch writes nothing; a null batch or a null entry is refused (<see cref="OutboxBatch.Require"/>). The
        /// default saves the entries one by one, so an existing implementation keeps working; a store with a bulk form
        /// overrides it to write them together.
        /// </summary>
        async Task SaveManyAsync(IEnumerable<OutboxEntry> entries, CancellationToken cancellationToken = default)
        {
            foreach (var entry in OutboxBatch.Require(entries))
            {
                await SaveAsync(entry, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    /// <summary>TASK-1174: the one check every <see cref="IOutboxStore.SaveManyAsync"/> applies to its batch.</summary>
    public static class OutboxBatch
    {
        /// <summary>The batch as a list; refuses a null batch and names the position of a null entry.</summary>
        public static IReadOnlyList<OutboxEntry> Require(IEnumerable<OutboxEntry>? entries)
        {
            ArgumentNullException.ThrowIfNull(entries);
            var list = new List<OutboxEntry>(entries);
            for (var i = 0; i < list.Count; i++)
            {
                if (list[i] == null)
                    throw new ArgumentException($"The outbox batch holds a null entry at position {i}.", nameof(entries));
            }
            return list;
        }
    }
}
