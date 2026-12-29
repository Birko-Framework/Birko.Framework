using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Birko.Data.EventSourcing.Diffs;
using Birko.Data.EventSourcing.Events;
using Birko.Data.EventSourcing.Models;
using Birko.Data.EventSourcing.Stores;
using Birko.Data.InMemory.Stores;
using Birko.Data.Models;
using Birko.Serialization.Json;
using FluentAssertions;
using Xunit;

namespace Birko.Data.EventSourcing.Tests;

/// <summary>
/// TASK-1085 (FEATURE-025 D2): an entity rebuilt from its events: full, change-mode and mixed streams; a snapshot every N
/// updates, from which the rebuild starts; a rebuild to a given version.
/// </summary>
public class Task1085RebuildTests
{
    public class Item : AbstractModel, IEventSourced
    {
        public string? Name { get; set; }
        public int Score { get; set; }
        public List<string> Tags { get; set; } = new();
        public long Version { get; set; }
        public void ApplyEvent(IEvent @event) { }
        public IEvent[] GetUncommittedEvents() => Array.Empty<IEvent>();
        public void MarkEventsAsCommitted() { }
        public void LoadFromEvents(IEnumerable<IEvent> events) { }
    }

    private readonly SystemJsonSerializer _json = new();

    private static (AsyncStoreEventStore Events, AsyncInMemoryStore<Item> Inner) Stores() =>
        (new AsyncStoreEventStore(new AsyncInMemoryStore<EventRecord>()), new AsyncInMemoryStore<Item>());

    private static AsyncEventSourcingBulkStoreWrapper<AsyncInMemoryStore<Item>, Item> Wrap(
        (AsyncStoreEventStore Events, AsyncInMemoryStore<Item> Inner) s, EventSourcingOptions? options = null) =>
        new(s.Inner, s.Events, options: options);

    private static string State(Item? i) => i == null ? "none" : $"{i.Name}|{i.Score}|{string.Join(",", i.Tags)}|v{i.Version}";

    [Fact]
    public async Task A_change_mode_stream_rebuilds_to_what_the_store_holds()
    {
        var s = Stores();
        var store = Wrap(s, new EventSourcingOptions { Updates = UpdatePayload.Diff });
        var item = new Item { Guid = Guid.NewGuid(), Name = "a", Tags = { "x" } };
        await store.CreateAsync(item);
        item.Name = "b"; await store.UpdateAsync(item);
        item.Tags.Add("y"); item.Score = 3; await store.UpdateAsync(item);
        await store.UpdateAsync(x => x.Guid == item.Guid, x => x.Tags.Remove("x"));

        var rebuilt = await store.RebuildAsync(item.Guid!.Value);
        State(rebuilt).Should().Be(State(await s.Inner.ReadAsync(item.Guid.Value)));
        rebuilt!.Version.Should().Be(4);
    }

    [Fact]
    public async Task A_mixed_stream_rebuilds_full_events_written_before_the_switch_then_diffs()
    {
        var s = Stores();
        var item = new Item { Guid = Guid.NewGuid(), Name = "a" };
        var full = Wrap(s);
        await full.CreateAsync(item);
        item.Score = 1; await full.UpdateAsync(item);

        var diff = Wrap(s, new EventSourcingOptions { Updates = UpdatePayload.Diff });
        item.Name = "after the switch"; await diff.UpdateAsync(item);
        item.Tags.Add("t"); await diff.UpdateAsync(item);

        (await s.Events.ReadAsync(item.Guid!.Value)).Select(e => EventMetadata.Read(e).Payload)
            .Should().Equal(EventPayloadKind.Full, EventPayloadKind.Full, EventPayloadKind.Diff, EventPayloadKind.Diff);
        State(await diff.RebuildAsync(item.Guid.Value)).Should().Be(State(await s.Inner.ReadAsync(item.Guid.Value)));
    }

    [Fact]
    public async Task A_snapshot_is_written_every_N_versions_and_a_rebuild_needs_nothing_before_it()
    {
        var s = Stores();
        var store = Wrap(s, new EventSourcingOptions { Updates = UpdatePayload.Diff, SnapshotEvery = 3 });
        var item = new Item { Guid = Guid.NewGuid(), Name = "n0" };
        await store.CreateAsync(item);
        for (var i = 1; i <= 6; i++) { item.Name = "n" + i; item.Score = i; await store.UpdateAsync(item); }

        var events = (await s.Events.ReadAsync(item.Guid!.Value)).ToList();
        events.Select(e => EventMetadata.Read(e).Payload).Should().Equal(
            EventPayloadKind.Full, EventPayloadKind.Diff, EventPayloadKind.Snapshot, EventPayloadKind.Diff,
            EventPayloadKind.Diff, EventPayloadKind.Snapshot, EventPayloadKind.Diff);

        var fromSnapshot = new EntityRebuilder(_json).Rebuild<Item>(events.Where(e => e.Version >= 6));
        State(fromSnapshot).Should().Be(State(await store.RebuildAsync(item.Guid.Value)), "the latest snapshot holds the whole state");
        State(fromSnapshot).Should().Be(State(await s.Inner.ReadAsync(item.Guid.Value)));

        var invalid = () => new AsyncEventSourcingStoreWrapper<AsyncInMemoryStore<Item>, Item>(s.Inner, s.Events, options: new EventSourcingOptions { SnapshotEvery = 0 });
        invalid.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public async Task A_rebuild_to_a_version_stops_there()
    {
        var s = Stores();
        var store = Wrap(s, new EventSourcingOptions { Updates = UpdatePayload.Diff, SnapshotEvery = 2 });
        var item = new Item { Guid = Guid.NewGuid(), Name = "v1" };
        var seen = new List<string>();
        await store.CreateAsync(item);
        seen.Add(State(await s.Inner.ReadAsync(item.Guid!.Value)));
        for (var i = 2; i <= 5; i++)
        {
            item.Name = "v" + i;
            await store.UpdateAsync(item);
            seen.Add(State(await s.Inner.ReadAsync(item.Guid.Value)));
        }
        for (var v = 1; v <= 5; v++)
            State(await store.RebuildAsync(item.Guid.Value, v)).Should().Be(seen[v - 1].Replace("|v5", "|v" + v), $"version {v}");
    }

    [Fact]
    public async Task A_full_stream_rebuilds_and_a_deleted_entity_rebuilds_as_none()
    {
        var s = Stores();
        var store = Wrap(s);
        var item = new Item { Guid = Guid.NewGuid(), Name = "a" };
        await store.CreateAsync(item);
        item.Name = "b"; await store.UpdateAsync(item);
        State(await store.RebuildAsync(item.Guid!.Value)).Should().Be("b|0||v2");

        await store.DeleteAsync(item);
        (await store.RebuildAsync(item.Guid.Value)).Should().BeNull("deleted");
        State(await store.RebuildAsync(item.Guid.Value, 2)).Should().Be("b|0||v2", "before the delete it existed");
        (await store.RebuildAsync(Guid.NewGuid())).Should().BeNull("no events, no entity");
    }

    [Fact]
    public void A_stream_that_starts_with_a_diff_is_refused()
    {
        var diff = new DomainEvent(Guid.NewGuid(), 1, "Updated", _json.Serialize(new EntityDiff()))
        {
            Metadata = EventMetadata.Write(new EventMetadata { Payload = EventPayloadKind.Diff, Operation = EventOperation.Updated }),
        };
        var act = () => new EntityRebuilder(_json).Rebuild<Item>(new IEvent[] { diff });
        act.Should().Throw<InvalidOperationException>().WithMessage("*starts with a diff*TASK-1085*");
    }
}
