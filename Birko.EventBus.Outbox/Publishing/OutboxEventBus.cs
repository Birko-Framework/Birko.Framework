using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Birko.EventBus.Enrichment;
using Birko.MessageQueue.Serialization;
using Birko.Time;

namespace Birko.EventBus.Outbox.Publishing
{
    /// <summary>
    /// IEventBus decorator that writes events to the outbox store instead of publishing directly.
    /// The event is persisted in the same transaction as the business data (when using a shared DB connection).
    /// The <see cref="OutboxProcessor"/> picks up pending entries and publishes them via the inner event bus.
    /// </summary>
    public class OutboxEventBus : IEventBus
    {
        private readonly IEventBus _inner;
        private readonly IOutboxStore _store;
        private readonly IMessageSerializer _serializer;
        private readonly IReadOnlyList<IEventEnricher> _enrichers;
        private volatile bool _disposed; // SH-L116: written by Dispose, read by every other thread
        private readonly IDateTimeProvider _clock;

        /// <summary>
        /// Creates a new outbox event bus decorator.
        /// </summary>
        /// <param name="inner">The inner event bus (e.g., DistributedEventBus) used for actual publishing by the processor.</param>
        /// <param name="store">The outbox persistence store.</param>
        /// <param name="serializer">Serializer for event payloads. Defaults to JsonMessageSerializer.</param>
        /// <param name="enrichers">Event enrichers to run before persisting.</param>
        /// <param name="clock">Stamps each entry's CreatedAt (SH-L123), so it agrees with the processor's retention
        /// cutoff when both are given the same clock. Defaults to the system clock.</param>
        public OutboxEventBus(
            IEventBus inner,
            IOutboxStore store,
            IMessageSerializer? serializer = null,
            IEnumerable<IEventEnricher>? enrichers = null,
            IDateTimeProvider? clock = null)
        {
            _clock = clock ?? new SystemDateTimeProvider();
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _serializer = serializer ?? new JsonMessageSerializer();
            _enrichers = enrichers != null ? new List<IEventEnricher>(enrichers) : [];
        }

        /// <summary>
        /// Writes the event to the outbox store instead of publishing directly.
        /// The OutboxProcessor will publish it later.
        /// </summary>
        public async Task PublishAsync<TEvent>(TEvent @event, CancellationToken cancellationToken = default) where TEvent : IEvent
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            await _store.SaveAsync(await ToEntryAsync(@event, cancellationToken).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// TASK-1174: writes several events to the outbox in one store call (<see cref="IOutboxStore.SaveManyAsync"/>), each
        /// enriched and stamped as <see cref="PublishAsync{TEvent}"/> does. An empty batch writes nothing; a null batch or a
        /// null event is refused before anything is written.
        /// </summary>
        public async Task PublishManyAsync<TEvent>(IEnumerable<TEvent> events, CancellationToken cancellationToken = default) where TEvent : IEvent
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            ArgumentNullException.ThrowIfNull(events);
            var list = new List<TEvent>(events);
            for (var i = 0; i < list.Count; i++)
            {
                if (list[i] == null)
                    throw new ArgumentException($"The event batch holds a null event at position {i}.", nameof(events));
            }
            var entries = new List<OutboxEntry>(list.Count);
            foreach (var @event in list)
            {
                entries.Add(await ToEntryAsync(@event, cancellationToken).ConfigureAwait(false));
            }
            await _store.SaveManyAsync(entries, cancellationToken).ConfigureAwait(false);
        }

        private async Task<OutboxEntry> ToEntryAsync<TEvent>(TEvent @event, CancellationToken cancellationToken) where TEvent : IEvent
        {
            var context = EventContext.From(@event);

            // Run enrichers to populate context (correlation, tenant, etc.)
            foreach (var enricher in _enrichers)
            {
                await enricher.EnrichAsync(@event, context, cancellationToken).ConfigureAwait(false);
            }

            var entry = new OutboxEntry
            {
                EventGuid = @event.EventGuid,
                EventType = @event.GetType().AssemblyQualifiedName!,
                Payload = _serializer.Serialize(@event),
                Source = @event.Source,
                CorrelationGuid = context.CorrelationGuid,
                TenantGuid = context.TenantGuid,
                Headers = new Dictionary<string, string>(context.Metadata),
                CreatedAt = _clock.UtcNow
            };
            return entry;
        }

        /// <summary>
        /// Delegates subscription to the inner event bus.
        /// </summary>
        public IEventSubscription Subscribe<TEvent>(IEventHandler<TEvent> handler) where TEvent : IEvent
        {
            // SH-L120: refused here, naming this bus; it forwarded to the disposed inner bus.
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _inner.Subscribe(handler);
        }

        /// <summary>
        /// Gets the inner event bus (used by OutboxProcessor for actual publishing).
        /// </summary>
        internal IEventBus Inner => _inner;

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _inner.Dispose();
        }
    }
}
