using System;
using System.Collections.Generic;
using Birko.Data.Stores;
using Birko.EventBus.Outbox.Stores.Models;
using Birko.Data.SQL.UnitOfWork;

namespace Birko.EventBus.Outbox.Stores
{
    /// <summary>
    /// Which backends can hold the outbox (TASK-1043), and on which of them an outbox write shares the business write's
    /// transaction.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>The claim needs a compare-and-set.</b> Two processors polling one outbox must not both publish an entry, so
    /// every claim and mark is an <see cref="IAsyncConditionalUpdateStore{T}.UpdateIfAsync"/>. A backend whose store has
    /// none (JSON, XML) is refused, with no opt-in: there it is a double publish, not a weaker guarantee.
    /// </para>
    /// <para>
    /// <b>The outbox promise needs the business transaction.</b> An event is published if and only if the write that
    /// produced it survived only when the outbox row is written in that write's transaction (rule 6). On the backends in
    /// <see cref="Transactional"/> a store from the same factory joins the unit of work the business write runs in
    /// (<c>SqlUnitOfWork</c>, <c>MongoDbUnitOfWork</c>, <c>RavenDbUnitOfWork</c>), measured by a rollback test on each.
    /// On the others the outbox write stands alone: Cosmos DB's batch covers one partition and is never ambient,
    /// Elasticsearch and InMemory have no transaction. There a crash between the two writes leaves a change with no
    /// event, or an event for a change that rolled back, so those backends need the caller's explicit
    /// <c>allowNonTransactional</c> (rule 55: an option the backend cannot keep is refused, not accepted and ignored).
    /// </para>
    /// <para>
    /// The outbox enlists only when the business write goes through the same backend and database. An outbox on another
    /// database than the business data is non-transactional on any backend; that the factory cannot see.
    /// </para>
    /// </remarks>
    public static class OutboxStoreBackends
    {
        /// <summary>Backends on which an outbox write rolls back with the business write in one unit of work (measured).</summary>
        public static IReadOnlyCollection<string> Transactional { get; } =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "SqLite", "PostgreSQL", "MySQL", "MSSql", "MongoDB", "RavenDB" };

        /// <summary>Whether an outbox write on <paramref name="factory"/>'s backend can share the business write's transaction.</summary>
        public static bool IsTransactional(IStoreFactory factory)
        {
            ArgumentNullException.ThrowIfNull(factory);
            return Transactional.Contains(factory.Backend);
        }

        /// <summary>
        /// The outbox store on <paramref name="factory"/>'s backend, or an <see cref="ArgumentException"/> naming why the
        /// backend cannot hold it.
        /// </summary>
        public static IAsyncConditionalUpdateStore<OutboxEntryModel> Require(IStoreFactory factory, bool allowNonTransactional)
        {
            ArgumentNullException.ThrowIfNull(factory);
            if (factory.GetAsyncStore<OutboxEntryModel>() is not IAsyncConditionalUpdateStore<OutboxEntryModel> store)
                throw new ArgumentException(
                    $"The '{factory.Backend}' store backend cannot hold the outbox: its store has no compare-and-set "
                    + "(IAsyncConditionalUpdateStore), so two processors could both claim and publish an entry.", nameof(factory));

            if (!allowNonTransactional && !IsTransactional(factory))
                throw new ArgumentException(
                    $"On the '{factory.Backend}' store backend the outbox write cannot share the business write's transaction, "
                    + "so a crash between them leaves a change with no event or an event for a change that rolled back. Pass "
                    + "allowNonTransactional: true to accept that, or use a backend that can (SQL, MongoDB, RavenDB).", nameof(factory));

            return store;
        }
    }
}
