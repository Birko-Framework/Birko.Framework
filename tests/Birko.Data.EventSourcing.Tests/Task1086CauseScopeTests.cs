using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Birko.Data.EventSourcing.Events;
using Birko.Data.EventSourcing.Models;
using Birko.Data.EventSourcing.Stores;
using Birko.Data.InMemory.Stores;
using Birko.Data.Models;
using FluentAssertions;
using Xunit;

namespace Birko.Data.EventSourcing.Tests;

/// <summary>
/// TASK-1086 (FEATURE-025 D8, D11): a named cause around a block of writes reaches every event written inside it, with no
/// need to pass it to each save; the event is named after it and its metadata holds the operation; across awaits and work
/// started inside; nested, the innermost wins; on the sync and async wrappers; outside, events are unchanged.
/// </summary>
public class Task1086CauseScopeTests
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

    private static readonly Dictionary<string, string?> Batch = new() { ["batch"] = "42" };
    private static readonly Dictionary<string, string?> File = new() { ["file"] = "rpo.csv" };

    private static (AsyncStoreEventStore Events, AsyncEventSourcingBulkStoreWrapper<AsyncInMemoryStore<Item>, Item> Store) Async(EventSourcingOptions? options = null)
    {
        var events = new AsyncStoreEventStore(new AsyncInMemoryStore<EventRecord>());
        return (events, new AsyncEventSourcingBulkStoreWrapper<AsyncInMemoryStore<Item>, Item>(new AsyncInMemoryStore<Item>(), events, options: options));
    }

    [Fact]
    public async Task Writes_inside_a_cause_carry_it_and_writes_outside_are_unchanged()
    {
        var (events, store) = Async();
        var item = new Item { Guid = Guid.NewGuid(), Name = "a" };
        await store.CreateAsync(item);
        using (EventCauseScope.Begin("RPO import", Batch, File))
        {
            item.Name = "b";
            await store.UpdateAsync(item);
            await store.DeleteAsync(item);
        }
        await store.CreateAsync(new Item { Guid = Guid.NewGuid(), Name = "after" });

        var history = (await events.ReadAsync(item.Guid!.Value)).ToList();
        history.Select(e => e.EventType).Should().Equal("Created", "RPO import", "RPO import");
        history[0].Metadata.Should().BeNull("outside a cause the event is exactly as before");
        var updated = EventMetadata.Read(history[1]);
        (updated.Payload, updated.Operation).Should().Be((EventPayloadKind.Full, EventOperation.Updated));
        updated.Cause!.Parameters.Should().Equal(Batch);
        updated.Cause.Context.Should().Equal(File);
        EventMetadata.Read(history[2]).Operation.Should().Be(EventOperation.Deleted, "the operation stays known");
        (await store.RebuildAsync(item.Guid.Value)).Should().BeNull("a rebuild reads the operation from the metadata");
        EventCauseScope.Current.Should().BeNull();
    }

    [Fact]
    public async Task Diff_events_carry_the_cause_too()
    {
        var (events, store) = Async(new EventSourcingOptions { Updates = UpdatePayload.Diff });
        var item = new Item { Guid = Guid.NewGuid(), Name = "a" };
        await store.CreateAsync(item);
        using (EventCauseScope.Begin("change name"))
        {
            item.Name = "b";
            await store.UpdateAsync(item);
        }
        var last = (await events.ReadAsync(item.Guid!.Value)).Last();
        last.EventType.Should().Be("change name");
        var metadata = EventMetadata.Read(last);
        (metadata.Payload, metadata.Operation, metadata.Cause!.Name).Should().Be((EventPayloadKind.Diff, EventOperation.Updated, "change name"));
        (await store.RebuildAsync(item.Guid.Value))!.Name.Should().Be("b");
    }

    [Fact]
    public async Task The_cause_flows_across_awaits_into_started_work_and_nests()
    {
        var (events, store) = Async();
        var a = new Item { Guid = Guid.NewGuid() };
        var b = new Item { Guid = Guid.NewGuid() };
        var c = new Item { Guid = Guid.NewGuid() };
        using (EventCauseScope.Begin("outer"))
        {
            await Task.Yield();
            await Task.Run(() => store.CreateAsync(a)); // started inside the scope
            using (EventCauseScope.Begin("inner"))
            {
                await store.CreateAsync(b);
            }
            EventCauseScope.Current!.Name.Should().Be("outer", "leaving the inner scope restores the outer one");
            await store.CreateAsync(c);
        }
        (await events.ReadAsync(a.Guid!.Value)).Single().EventType.Should().Be("outer");
        (await events.ReadAsync(b.Guid!.Value)).Single().EventType.Should().Be("inner", "the innermost wins");
        (await events.ReadAsync(c.Guid!.Value)).Single().EventType.Should().Be("outer");
    }

    [Fact]
    public async Task Parallel_flows_keep_their_own_causes()
    {
        var (events, store) = Async();
        var items = Enumerable.Range(0, 8).Select(_ => new Item { Guid = Guid.NewGuid() }).ToList();
        await Task.WhenAll(items.Select((item, i) => Task.Run(async () =>
        {
            using (EventCauseScope.Begin("job " + i))
            {
                await Task.Yield();
                await store.CreateAsync(item);
            }
        })));
        for (var i = 0; i < items.Count; i++)
            (await events.ReadAsync(items[i].Guid!.Value)).Single().EventType.Should().Be("job " + i);
    }

    [Fact]
    public void The_sync_wrapper_carries_it()
    {
        var events = new AsyncStoreEventStore(new AsyncInMemoryStore<EventRecord>());
        var sync = new SyncOver(events);
        var store = new EventSourcingStoreWrapper<InMemoryStore<Item>, Item>(new InMemoryStore<Item>(), sync);
        var item = new Item { Guid = Guid.NewGuid() };
        using (EventCauseScope.Begin("filing X")) store.Create(item);
        var created = sync.Read(item.Guid!.Value).Single();
        (created.EventType, EventMetadata.Read(created).Operation).Should().Be(("filing X", EventOperation.Created));
    }

    [Fact]
    public void A_cause_needs_a_name()
    {
        var act = () => EventCauseScope.Begin(" ");
        act.Should().Throw<ArgumentException>().WithMessage("*needs a name*TASK-1086*");
    }

    /// <summary>The sync face of the async event store, for the sync wrapper.</summary>
    private sealed class SyncOver : IEventStore
    {
        private readonly IAsyncEventStore _inner;
        public SyncOver(IAsyncEventStore inner) => _inner = inner;
        public void Append(IEvent e) => _inner.AppendAsync(e).GetAwaiter().GetResult();
        public void AppendRange(IEnumerable<IEvent> events) => _inner.AppendRangeAsync(events).GetAwaiter().GetResult();
        public IEnumerable<IEvent> Read(Guid id) => _inner.ReadAsync(id).GetAwaiter().GetResult();
        public IEnumerable<IEvent> ReadUpToVersion(Guid id, long max) => _inner.ReadUpToVersionAsync(id, max).GetAwaiter().GetResult();
        public IEnumerable<IEvent> ReadFromVersion(Guid id, long from) => _inner.ReadFromVersionAsync(id, from).GetAwaiter().GetResult();
        public long GetVersion(Guid id) => _inner.GetVersionAsync(id).GetAwaiter().GetResult();
        public IEnumerable<IEvent> ReadAllFrom(DateTime from) => _inner.ReadAllFromAsync(from).GetAwaiter().GetResult();
    }
}
