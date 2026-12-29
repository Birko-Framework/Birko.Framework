using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Birko.Data.EventSourcing.Events;
using Birko.Data.EventSourcing.Models;
using Birko.Data.EventSourcing.Stores;
using Birko.Data.InMemory.Stores;
using Birko.Data.Models;
using Birko.EventBus.EventSourcing;
using FluentAssertions;
using Xunit;

namespace Birko.EventBus.Tests.EventSourcing;

using IEvent = Birko.Data.EventSourcing.Events.IEvent; // Birko.EventBus has an IEvent of its own

/// <summary>
/// TASK-1088 (FEATURE-025 D7; the user's decision: the event as it is, with typed readers): a subscriber to the event-sourcing
/// bridge tells a full event from a diff and reads either; a store in full mode publishes exactly what it did before.
/// </summary>
public class Task1088BusDiffEventsTests
{
    public class Item : AbstractModel, IEventSourced
    {
        public string? Name { get; set; }
        public long Version { get; set; }
        public void ApplyEvent(IEvent @event) { }
        public IEvent[] GetUncommittedEvents() => Array.Empty<IEvent>();
        public void MarkEventsAsCommitted() { }
        public void LoadFromEvents(IEnumerable<IEvent> events) { }
    }

    private static async Task<List<IEvent>> History(EventSourcingOptions? options, Action? inside = null)
    {
        var events = new AsyncStoreEventStore(new AsyncInMemoryStore<EventRecord>());
        var store = new AsyncEventSourcingStoreWrapper<AsyncInMemoryStore<Item>, Item>(new AsyncInMemoryStore<Item>(), events, options: options);
        var item = new Item { Guid = Guid.NewGuid(), Name = "a" };
        await store.CreateAsync(item);
        item.Name = "b";
        using (EventCauseScope.Begin("rename")) await store.UpdateAsync(item);
        return (await events.ReadAsync(item.Guid!.Value)).ToList();
    }

    [Fact]
    public async Task A_full_mode_event_reads_as_a_whole_entity_and_is_published_as_before()
    {
        var created = new DomainEventPublished((await History(null))[0]);
        var metadata = created.GetMetadata();
        (metadata.Payload, metadata.Operation).Should().Be((EventPayloadKind.Full, EventOperation.Created));
        created.ReadEntity<Item>()!.Name.Should().Be("a");
        var act = () => created.ReadDiff();
        act.Should().Throw<InvalidOperationException>().WithMessage("*whole entity, not a diff*TASK-1088*");

        // The message a distributed bus carries keeps exactly its fields: the readers are methods.
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(created));
        json.RootElement.EnumerateObject().Select(p => p.Name).Should().NotContain(new[] { "Payload", "Operation", "Cause", "Diff", "Entity" });
        created.Metadata.Should().BeNull("a store in full mode writes events with no metadata, as before");
    }

    [Fact]
    public async Task A_diff_event_reads_as_a_diff_with_its_cause()
    {
        var updated = new DomainEventPublished((await History(new EventSourcingOptions { Updates = UpdatePayload.Diff }))[1]);
        var metadata = updated.GetMetadata();
        (metadata.Payload, metadata.Operation, metadata.Cause!.Name).Should().Be((EventPayloadKind.Diff, EventOperation.Updated, "rename"));
        updated.DomainEventType.Should().Be("rename");
        var diff = updated.ReadDiff();
        diff.Changes.Should().ContainSingle(c => c.Path.SequenceEqual(new[] { "Name" }));
        var act = () => updated.ReadEntity<Item>();
        act.Should().Throw<InvalidOperationException>().WithMessage("*holds a diff, not a whole entity*TASK-1088*");
    }

    [Fact]
    public void Metadata_the_bridge_cannot_read_is_refused_by_name()
    {
        var foreign = new DomainEventPublished(new DomainEvent(Guid.NewGuid(), 1, "Updated", "{}") { Metadata = "{\"by\":\"someone\"}" });
        var act = () => foreign.GetMetadata();
        act.Should().Throw<FormatException>().WithMessage("*is not Birko event metadata*");
    }
}
