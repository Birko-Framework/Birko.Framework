using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Birko.EventBus.Outbox.Publishing;
using Birko.EventBus.Outbox.Stores;
using Birko.Time;
using FluentAssertions;
using Xunit;

namespace Birko.EventBus.Outbox.Tests;

/// <summary>
/// TASK-1174: several outbox entries in one call. <see cref="IOutboxStore.SaveManyAsync"/> and
/// <see cref="IOutboxStore.EnsureSchemaAsync"/> are interface members with defaults, so an implementation written before them
/// keeps compiling and saves a batch one entry at a time; <see cref="OutboxEventBus.PublishManyAsync{TEvent}"/> enriches and
/// stamps each event as <c>PublishAsync</c> does.
/// </summary>
public class Task1174OutboxBatchTests
{
    private sealed class TestEvent : IEvent
    {
        public Guid EventGuid { get; set; } = Guid.NewGuid();
        public DateTime OccurredAt { get; set; } = DateTime.UtcNow;
        public string Source { get; set; } = "test";
    }

    private sealed class NoBus : IEventBus
    {
        public Task PublishAsync<TEvent>(TEvent @event, CancellationToken ct = default) where TEvent : IEvent => Task.CompletedTask;
        public IEventSubscription Subscribe<TEvent>(IEventHandler<TEvent> handler) where TEvent : IEvent => throw new NotSupportedException();
        public void Dispose() { }
    }

    /// <summary>An implementation written before TASK-1174: it has neither new member.</summary>
    private sealed class OldStore : IOutboxStore
    {
        public readonly List<OutboxEntry> Saved = new();
        public Task SaveAsync(OutboxEntry entry, CancellationToken cancellationToken = default) { Saved.Add(entry); return Task.CompletedTask; }
        public Task<IReadOnlyList<OutboxEntry>> GetPendingAsync(int batchSize, int maxAttempts, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<OutboxEntry>>(Saved);
        public Task MarkPublishedAsync(OutboxEntry entry, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task MarkFailedAsync(OutboxEntry entry, string error, int maxAttempts, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CleanupAsync(DateTime cutoffDate, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private static OutboxEntry Entry() => new() { EventGuid = Guid.NewGuid(), EventType = "T", Payload = "{}", Source = "t", CreatedAt = DateTime.UtcNow };

    [Fact]
    public async Task An_implementation_written_before_keeps_working_one_entry_at_a_time()
    {
        IOutboxStore store = new OldStore();
        var entries = new[] { Entry(), Entry() };

        await store.EnsureSchemaAsync();
        await store.SaveManyAsync(entries);

        ((OldStore)store).Saved.Should().Equal(entries);
        await FluentActions.Awaiting(() => store.SaveManyAsync(new[] { Entry(), null! })).Should().ThrowAsync<ArgumentException>().WithMessage("*position 1*");
    }

    [Fact]
    public async Task The_in_memory_store_saves_a_batch_and_a_refused_batch_adds_nothing()
    {
        var store = new InMemoryOutboxStore();
        var entries = new[] { Entry(), Entry(), Entry() };

        await store.SaveManyAsync(entries);
        (await store.GetPendingAsync(10, 5)).Select(e => e.Guid).Should().BeEquivalentTo(entries.Select(e => e.Guid));

        var fresh = new InMemoryOutboxStore();
        await FluentActions.Awaiting(() => fresh.SaveManyAsync(new[] { Entry(), null! })).Should().ThrowAsync<ArgumentException>();
        (await fresh.GetPendingAsync(10, 5)).Should().BeEmpty("the batch is checked before anything is added");
        await FluentActions.Awaiting(() => fresh.SaveManyAsync(null!)).Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task PublishMany_writes_every_event_stamped_and_refuses_a_null_event_before_writing()
    {
        var store = new InMemoryOutboxStore();
        var clock = new TestDateTimeProvider(new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var bus = new OutboxEventBus(new NoBus(), store, clock: clock);
        var events = new[] { new TestEvent(), new TestEvent() };

        await bus.PublishManyAsync(events);

        var saved = await store.GetPendingAsync(10, 5);
        saved.Select(e => e.EventGuid).Should().BeEquivalentTo(events.Select(e => e.EventGuid));
        saved.Should().OnlyContain(e => e.CreatedAt == clock.UtcNow && e.EventType == typeof(TestEvent).AssemblyQualifiedName);

        var empty = new InMemoryOutboxStore();
        var emptyBus = new OutboxEventBus(new NoBus(), empty);
        await emptyBus.PublishManyAsync(Array.Empty<TestEvent>());
        await FluentActions.Awaiting(() => emptyBus.PublishManyAsync(new[] { new TestEvent(), null! })).Should().ThrowAsync<ArgumentException>();
        (await empty.GetPendingAsync(10, 5)).Should().BeEmpty();
    }
}
