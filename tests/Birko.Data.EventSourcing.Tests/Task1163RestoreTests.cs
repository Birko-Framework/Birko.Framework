using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Birko.Data.EventSourcing.Diffs;
using Birko.Data.EventSourcing.Events;
using Birko.Data.EventSourcing.Models;
using Birko.Data.EventSourcing.Stores;
using Birko.Data.Exceptions;
using Birko.Data.InMemory.Stores;
using Birko.Data.Models;
using FluentAssertions;
using Xunit;

namespace Birko.Data.EventSourcing.Tests;

/// <summary>
/// TASK-1163 (FEATURE-025 D13): a record restored to an earlier version, written as a new update under a "restore" cause; the
/// history gains a change and loses nothing; fields that were never recorded keep their current value and are reported.
/// </summary>
public class Task1163RestoreTests
{
    public class Item : AbstractModel, IEventSourced
    {
        public string? Name { get; set; }
        public int Score { get; set; }
        [EventMask] public string? Secret { get; set; }
        [EventIgnore] public string? Session { get; set; }
        public long Version { get; set; }
        public void ApplyEvent(IEvent @event) { }
        public IEvent[] GetUncommittedEvents() => Array.Empty<IEvent>();
        public void MarkEventsAsCommitted() { }
        public void LoadFromEvents(IEnumerable<IEvent> events) { }
    }

    private static (AsyncStoreEventStore Events, AsyncInMemoryStore<Item> Inner, AsyncEventSourcingStoreWrapper<AsyncInMemoryStore<Item>, Item> Store) Setup(UpdatePayload mode)
    {
        var events = new AsyncStoreEventStore(new AsyncInMemoryStore<EventRecord>());
        var inner = new AsyncInMemoryStore<Item>();
        return (events, inner, new AsyncEventSourcingStoreWrapper<AsyncInMemoryStore<Item>, Item>(inner, events, options: new EventSourcingOptions { Updates = mode }));
    }

    [Theory]
    [InlineData(UpdatePayload.Full)]
    [InlineData(UpdatePayload.Diff)]
    public async Task A_record_is_restored_as_a_new_change_under_a_restore_cause(UpdatePayload mode)
    {
        var (events, inner, store) = Setup(mode);
        var item = new Item { Guid = Guid.NewGuid(), Name = "v1", Score = 1, Secret = "s1", Session = "x1" };
        await store.CreateAsync(item);
        item.Name = "v2"; item.Score = 2; item.Secret = "s2"; item.Session = "x2";
        await store.UpdateAsync(item);
        item.Name = "v3"; await store.UpdateAsync(item);

        var result = await store.RestoreAsync(item.Guid!.Value, 1);

        result.Changed.Should().BeTrue();
        var stored = (await inner.ReadAsync(item.Guid.Value))!;
        (stored.Name, stored.Score).Should().Be(("v1", 1), "the state at version 1");
        (stored.Secret, stored.Session).Should().Be(("s2", "x2"), "never recorded, so they keep their current values");
        result.NotRestored.Should().Equal("Secret", "Session");

        var history = (await events.ReadAsync(item.Guid.Value)).ToList();
        history.Should().HaveCount(4, "the history gains a change and loses nothing");
        var restore = history.Last();
        restore.Version.Should().Be(4);
        restore.EventType.Should().Be("restore");
        EventMetadata.Read(restore).Cause!.Parameters["version"].Should().Be("1");
    }

    [Fact]
    public async Task Restoring_to_the_current_state_writes_nothing()
    {
        var (events, _, store) = Setup(UpdatePayload.Full);
        var item = new Item { Guid = Guid.NewGuid(), Name = "a" };
        await store.CreateAsync(item);
        item.Name = "b"; await store.UpdateAsync(item);

        (await store.RestoreAsync(item.Guid!.Value, 2)).Changed.Should().BeFalse();
        (await events.ReadAsync(item.Guid.Value)).Should().HaveCount(2, "even in full mode, which writes every update");
    }

    [Fact]
    public async Task A_version_before_the_record_existed_or_a_deleted_record_is_refused()
    {
        var (_, _, store) = Setup(UpdatePayload.Full);
        var item = new Item { Guid = Guid.NewGuid(), Name = "a" };
        await store.CreateAsync(item);
        var before = () => store.RestoreAsync(item.Guid!.Value, 0);
        await before.Should().ThrowAsync<InvalidOperationException>().WithMessage("*did not exist at version 0*TASK-1163*");

        await store.DeleteAsync(item);
        var deleted = () => store.RestoreAsync(item.Guid!.Value, 1);
        await deleted.Should().ThrowAsync<EntityNotFoundException>();
    }

    [Fact]
    public void The_sync_wrapper_restores_too()
    {
        var events = new AsyncStoreEventStore(new AsyncInMemoryStore<EventRecord>());
        var sync = new SyncOver(events);
        var inner = new InMemoryStore<Item>();
        var store = new EventSourcingStoreWrapper<InMemoryStore<Item>, Item>(inner, sync, options: new EventSourcingOptions { Updates = UpdatePayload.Diff });
        var item = new Item { Guid = Guid.NewGuid(), Name = "v1" };
        store.Create(item);
        item.Name = "v2"; store.Update(item);

        store.Restore(item.Guid!.Value, 1).Changed.Should().BeTrue();
        inner.Read(item.Guid.Value)!.Name.Should().Be("v1");
        sync.Read(item.Guid.Value).Last().EventType.Should().Be("restore");
    }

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
