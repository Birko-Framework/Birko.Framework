using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Birko.Data.EventSourcing.Diffs;
using Birko.Data.EventSourcing.Events;
using Birko.Data.EventSourcing.Models;
using Birko.Data.EventSourcing.Stores;
using Birko.Data.Exceptions;
using Birko.Data.InMemory.Stores;
using Birko.Data.Models;
using Birko.Data.Stores;
using Birko.Serialization.Json;
using FluentAssertions;
using Xunit;

namespace Birko.Data.EventSourcing.Tests;

/// <summary>
/// TASK-1084 (FEATURE-025 D1, D3, D10): a wrapped store's update events hold the whole entity (the default, as before) or
/// only what changed, on every update path of the sync and async wrappers.
/// </summary>
public class Task1084DiffModeTests
{
    public class Item : AbstractModel, IEventSourced
    {
        public string? Name { get; set; }
        public int Score { get; set; }
        public List<string> Tags { get; set; } = new();
        [EventIgnore] public string? Note { get; set; }
        public long Version { get; set; }
        public void ApplyEvent(IEvent @event) { }
        public IEvent[] GetUncommittedEvents() => Array.Empty<IEvent>();
        public void MarkEventsAsCommitted() { }
        public void LoadFromEvents(IEnumerable<IEvent> events) { }
    }

    /// <summary>An event store double (sync and async) that refuses a second event of one version, as the real ones do.</summary>
    private sealed class Events : IEventStore, IAsyncEventStore
    {
        public readonly List<IEvent> All = new();
        /// <summary>When set, the next version read answers this instead: a writer that read before another one wrote.</summary>
        public long? StaleVersion;

        public void Append(IEvent e)
        {
            if (All.Any(x => x.AggregateGuid == e.AggregateGuid && x.Version == e.Version))
                throw new EventStoreConcurrencyException(e.AggregateGuid, e.Version);
            All.Add(e);
        }
        public void AppendRange(IEnumerable<IEvent> events) { foreach (var e in events) Append(e); }
        public IEnumerable<IEvent> Read(Guid id) => All.Where(e => e.AggregateGuid == id).OrderBy(e => e.Version).ToList();
        public IEnumerable<IEvent> ReadUpToVersion(Guid id, long max) => Read(id).Where(e => e.Version <= max);
        public IEnumerable<IEvent> ReadFromVersion(Guid id, long from) => Read(id).Where(e => e.Version >= from);
        public long GetVersion(Guid id)
        {
            if (StaleVersion is long stale) { StaleVersion = null; return stale; }
            return All.Where(e => e.AggregateGuid == id).Select(e => e.Version).DefaultIfEmpty(0).Max();
        }
        public IEnumerable<IEvent> ReadAllFrom(DateTime from) => All.Where(e => e.OccurredAt >= from);
        public Task AppendAsync(IEvent e, CancellationToken ct = default) { Append(e); return Task.CompletedTask; }
        public Task AppendRangeAsync(IEnumerable<IEvent> events, CancellationToken ct = default) { AppendRange(events); return Task.CompletedTask; }
        public Task<IEnumerable<IEvent>> ReadAsync(Guid id, CancellationToken ct = default) => Task.FromResult(Read(id));
        public Task<IEnumerable<IEvent>> ReadUpToVersionAsync(Guid id, long max, CancellationToken ct = default) => Task.FromResult(ReadUpToVersion(id, max));
        public Task<IEnumerable<IEvent>> ReadFromVersionAsync(Guid id, long from, CancellationToken ct = default) => Task.FromResult(ReadFromVersion(id, from));
        public Task<long> GetVersionAsync(Guid id, CancellationToken ct = default) => Task.FromResult(GetVersion(id));
        public Task<IEnumerable<IEvent>> ReadAllFromAsync(DateTime from, CancellationToken ct = default) => Task.FromResult(ReadAllFrom(from));
    }

    private static readonly EventSourcingOptions DiffMode = new() { Updates = UpdatePayload.Diff };
    private readonly SystemJsonSerializer _json = new();

    private static Item New() => new() { Guid = Guid.NewGuid(), Name = "first", Score = 1, Tags = { "a" }, Note = "n1" };

    private EntityDiff DiffOf(IEvent e)
    {
        EventMetadata.Read(e).Payload.Should().Be(EventPayloadKind.Diff);
        return _json.Deserialize<EntityDiff>(e.EventData)!;
    }

    private static string Changes(EntityDiff d) => string.Join(" | ", d.Changes.Select(c => c.ToString()));

    [Fact]
    public async Task The_default_stays_full_byte_for_byte()
    {
        var events = new Events();
        var store = new AsyncEventSourcingBulkStoreWrapper<AsyncInMemoryStore<Item>, Item>(new AsyncInMemoryStore<Item>(), events);
        var item = New();
        await store.CreateAsync(item);
        item.Name = "second";
        await store.UpdateAsync(item);
        var updated = events.All.Last();
        (updated.EventType, updated.Metadata).Should().Be(("Updated", (string?)null), "full mode writes events exactly as before");
        updated.EventData.Should().Be(_json.Serialize(EventFieldPolicy.For(typeof(Item)).Redact(item, _json)));
    }

    [Fact]
    public async Task Every_async_update_path_appends_a_diff_event_per_changed_entity()
    {
        var events = new Events();
        var store = new AsyncEventSourcingBulkStoreWrapper<AsyncInMemoryStore<Item>, Item>(new AsyncInMemoryStore<Item>(), events, options: DiffMode);
        var a = New(); var b = New();
        await store.CreateAsync(new[] { a, b });
        EventMetadata.Read(events.All[0]).Payload.Should().Be(EventPayloadKind.Full, "create events stay full");

        a.Name = "single";
        await store.UpdateAsync(a);
        Changes(DiffOf(events.All.Last())).Should().Be("Name Set");

        a.Score = 2; b.Tags.Add("bulk");
        await store.UpdateAsync(new[] { a, b });
        events.All.TakeLast(2).Select(e => Changes(DiffOf(e))).Should().Equal("Score Set", "Tags ValueAdded");

        await store.UpdateAsync(x => x.Guid == b.Guid, x => x.Name = "action");
        Changes(DiffOf(events.All.Last())).Should().Be("Name Set");

        await store.UpdateAsync(x => x.Guid == a.Guid, new PropertyUpdate<Item>().Set(x => x.Score, 9));
        var last = DiffOf(events.All.Last());
        Changes(last).Should().Be("Score Set");
        (last.Changes[0].OldValue?.ToString(), last.Changes[0].NewValue?.ToString()).Should().Be(("2", "9"), "the old value travels with the new one");
        events.All.Select(e => e.Version).Where((_, i) => events.All[i].AggregateGuid == a.Guid).Should().Equal(1L, 2L, 3L, 4L);
    }

    [Fact]
    public void Every_sync_update_path_appends_a_diff_event_per_changed_entity()
    {
        var events = new Events();
        var store = new EventSourcingBulkStoreWrapper<InMemoryStore<Item>, Item>(new InMemoryStore<Item>(), events, options: DiffMode);
        var a = New(); var b = New();
        store.Create(new[] { a, b });

        a.Name = "single";
        store.Update(a);
        Changes(DiffOf(events.All.Last())).Should().Be("Name Set");

        a.Score = 2; b.Score = 3;
        store.Update(new[] { a, b });
        events.All.TakeLast(2).Select(e => Changes(DiffOf(e))).Should().Equal("Score Set", "Score Set");

        store.Update(x => x.Guid == b.Guid, x => x.Tags.Add("action"));
        Changes(DiffOf(events.All.Last())).Should().Be("Tags ValueAdded");

        store.Update(x => x.Guid == a.Guid, new PropertyUpdate<Item>().Set(x => x.Name, "property"));
        Changes(DiffOf(events.All.Last())).Should().Be("Name Set");
    }

    [Fact]
    public async Task An_update_with_no_stored_row_is_refused_not_diffed_against_nothing()
    {
        var events = new Events();
        var store = new AsyncEventSourcingStoreWrapper<AsyncInMemoryStore<Item>, Item>(new AsyncInMemoryStore<Item>(), events, options: DiffMode);
        var act = () => store.UpdateAsync(New());
        await act.Should().ThrowAsync<EntityNotFoundException>();
        events.All.Should().BeEmpty("nothing is appended");
    }

    [Fact]
    public async Task Nothing_changed_appends_no_event_and_keeps_the_version_but_still_saves()
    {
        var events = new Events();
        var inner = new AsyncInMemoryStore<Item>();
        var store = new AsyncEventSourcingStoreWrapper<AsyncInMemoryStore<Item>, Item>(inner, events, options: DiffMode);
        var item = New();
        await store.CreateAsync(item);

        item.Note = "changed only in an ignored field";
        await store.UpdateAsync(item);

        events.All.Should().ContainSingle("a re-import of unchanged data adds nothing (D10)");
        (await events.GetVersionAsync(item.Guid!.Value)).Should().Be(1);
        item.Version.Should().Be(1, "the entity's version does not move");
        (await inner.ReadAsync(item.Guid.Value))!.Note.Should().Be("changed only in an ignored field", "the store write still happens");
    }

    [Fact]
    public async Task A_second_writer_of_a_version_is_still_refused()
    {
        var events = new Events();
        var store = new AsyncEventSourcingStoreWrapper<AsyncInMemoryStore<Item>, Item>(new AsyncInMemoryStore<Item>(), events, options: DiffMode);
        var item = New();
        await store.CreateAsync(item);
        item.Name = "one";
        await store.UpdateAsync(item);

        events.StaleVersion = 1; // this writer read the version before the update above appended version 2
        item.Name = "two";
        var act = () => store.UpdateAsync(item);
        await act.Should().ThrowAsync<EventStoreConcurrencyException>();
    }

    [Fact]
    public async Task The_diffs_rebuild_the_stored_state()
    {
        var events = new Events();
        var inner = new AsyncInMemoryStore<Item>();
        var store = new AsyncEventSourcingBulkStoreWrapper<AsyncInMemoryStore<Item>, Item>(inner, events, options: DiffMode);
        var item = New();
        await store.CreateAsync(item);
        item.Name = "x"; await store.UpdateAsync(item);
        item.Tags.Add("y"); item.Score = 5; await store.UpdateAsync(item);
        await store.UpdateAsync(x => x.Guid == item.Guid, x => x.Tags.Remove("a"));

        var history = events.Read(item.Guid!.Value).ToList();
        var differ = new EntityDiffer();
        var state = _json.Deserialize<Item>(history[0].EventData)!;
        foreach (var e in history.Skip(1)) state = differ.Apply(state, DiffOf(e));
        var stored = (await inner.ReadAsync(item.Guid.Value))!;
        (state.Name, state.Score, string.Join(",", state.Tags)).Should().Be((stored.Name, stored.Score, string.Join(",", stored.Tags)));
        state.Note.Should().BeNull("an ignored field is not in the history: the documented limit");
    }
}
