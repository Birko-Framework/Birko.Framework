using System;
using Birko.Data.Stores;
using Birko.EventBus.Outbox.Extensions;
using Microsoft.Extensions.DependencyInjection;

namespace Birko.EventBus.Outbox.Stores
{
    /// <summary>Registers the outbox over a backend's store factory (TASK-1043).</summary>
    public static class OutboxStoresServiceCollectionExtensions
    {
        /// <summary>
        /// Registers the outbox, its processor and hosted service with a <see cref="FactoryOutboxStore"/> over
        /// <paramref name="factory"/>. The store is built here, so a backend that cannot hold the outbox is refused at
        /// registration (<see cref="OutboxStoreBackends"/>).
        /// </summary>
        /// <param name="services">The service collection.</param>
        /// <param name="factory">The backend, normally the one the business data is on.</param>
        /// <param name="configure">Outbox options; <c>MaxAttempts</c> is also the store's attempt cap.</param>
        /// <param name="allowNonTransactional">Accept a backend where the outbox write cannot share the business write's
        /// transaction (Cosmos DB, Elasticsearch, InMemory): a crash between the two can lose or orphan an event.</param>
        /// <exception cref="ArgumentException">The backend cannot hold the outbox, or needs <paramref name="allowNonTransactional"/>.</exception>
        public static IServiceCollection AddOutbox(this IServiceCollection services, IStoreFactory factory,
            Action<OutboxOptions>? configure = null, bool allowNonTransactional = false)
        {
            ArgumentNullException.ThrowIfNull(services);
            ArgumentNullException.ThrowIfNull(factory);
            var options = new OutboxOptions();
            configure?.Invoke(options);
            var store = new FactoryOutboxStore(factory, allowNonTransactional, maxAttempts: options.MaxAttempts);
            return services.AddOutbox(_ => store, configure);
        }
    }
}
