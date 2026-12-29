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
using FluentAssertions;
using Xunit;

namespace Birko.Data.EventSourcing.Tests;

/// <summary>
/// TASK-1166 (FEATURE-025 D13): undoing a cause also deletes what it created and recreates what it deleted, each record newest
/// change first; a created record changed since stays and is reported; each event names its entity type, so another store's
/// deleted record is never recreated as this store's.
/// </summary>
public class Task1166UndoCreatesDeletesTests
{
    public abstract class Sourced : AbstractModel, IEventSourced
    {
        public long Version { get; set; }
        public void ApplyEvent(IEvent @event) { }
        public IEvent[] GetUncommittedEvents() => Array.Empty<IEvent>();
        public void MarkEventsAsCommitted() { }
        public void LoadFromEvents(IEnumerable<IEvent> events) { }
    }

    public class Company : Sourced
    {
        public string? Name { get; set; }
        [EventMask] public string? Secret { get; set; }
    }

    public class Note : Sourced { public string? Text { get; set; } }

    private sealed class World
    {
        public AsyncStoreEventStore Events { get; } = new(new AsyncInMemoryStore<EventRecord>());
        public AsyncInMemoryStore<Company> Inner { get; } = new();
        public AsyncEventSourcingStoreWrapper<AsyncInMemoryStore<Company>, Company> Store { get; }
        public World(UpdatePayload mode = UpdatePayload.Diff) => Store = new(Inner, Events, options: new EventSourcingOptions { Updates = mode });
        public Task<Company?> ReadAsync(Guid id) => Inner.ReadAsync(id);
    }

    private static async Task<EventCause> InCauseAsync(string name, Func<Task> writes)
    {
        using (EventCauseScope.Begin(name))
        {
            var cause = EventCauseScope.Current!;
            await writes();
            return cause;
        }
    }

    [Theory]
    [InlineData(UpdatePayload.Full)]
    [InlineData(UpdatePayload.Diff)]
    public async Task A_cause_that_creates_updates_and_deletes_is_undone_whole(UpdatePayload mode)
    {
        var w = new World(mode);
        var kept = new Company { Guid = Guid.NewGuid(), Name = "kept" };
        var gone = new Company { Guid = Guid.NewGuid(), Name = "gone" };
        await w.Store.CreateAsync(kept);
        await w.Store.CreateAsync(gone);
        gone.Name = "gone, renamed"; await w.Store.UpdateAsync(gone);
        var made = new Company { Guid = Guid.NewGuid(), Name = "made" };
        var import = await InCauseAsync("RPO import", async () =>
        {
            await w.Store.CreateAsync(made);
            made.Name = "made, renamed"; await w.Store.UpdateAsync(made);
            kept.Name = "kept, renamed"; await w.Store.UpdateAsync(kept);
            await w.Store.DeleteAsync(gone);
        });

        var result = await w.Store.UndoCauseAsync(import);

        (await w.ReadAsync(made.Guid!.Value)).Should().BeNull("the cause created it");
        (await w.ReadAsync(kept.Guid!.Value))!.Name.Should().Be("kept");
        (await w.ReadAsync(gone.Guid!.Value))!.Name.Should().Be("gone, renamed", "recreated as it was before the delete");
        (result.Deleted, result.Recreated, result.Changed).Should().BeEquivalentTo((new[] { made.Guid.Value }, new[] { gone.Guid.Value }, new[] { kept.Guid.Value }));
        result.Conflicts.Should().BeEmpty();

        var goneHistory = (await w.Events.ReadAsync(gone.Guid.Value)).ToList();
        goneHistory.Select(e => e.Version).Should().Equal(1, 2, 3, 4);
        (goneHistory.Last().EventType, EventMetadata.Read(goneHistory.Last()).Operation).Should().Be(("undo RPO import", EventOperation.Created));
        (await w.Store.RebuildAsync(gone.Guid.Value))!.Name.Should().Be("gone, renamed", "a rebuild sees the recreation");
        EventMetadata.Read((await w.Events.ReadAsync(made.Guid.Value)).Last()).Operation.Should().Be(EventOperation.Deleted);
    }

    [Fact]
    public async Task A_created_record_changed_since_stays_and_is_reported()
    {
        var w = new World();
        var made = new Company { Guid = Guid.NewGuid(), Name = "made" };
        var import = await InCauseAsync("RPO import", () => w.Store.CreateAsync(made));
        made.Name = "edited by hand"; await w.Store.UpdateAsync(made);

        var result = await w.Store.UndoCauseAsync(import);

        (await w.ReadAsync(made.Guid!.Value))!.Name.Should().Be("edited by hand");
        var conflict = result.Conflicts.Should().ContainSingle().Subject;
        (conflict.AggregateGuid, conflict.Path, conflict.Reason).Should().Be((made.Guid.Value, "", "created by the cause, and changed since"));
        result.Deleted.Should().BeEmpty();
    }

    [Fact]
    public async Task A_deleted_record_present_again_is_reported_not_recreated_twice()
    {
        var w = new World();
        var gone = new Company { Guid = Guid.NewGuid(), Name = "gone" };
        await w.Store.CreateAsync(gone);
        var import = await InCauseAsync("RPO import", () => w.Store.DeleteAsync(gone));
        var again = new Company { Guid = gone.Guid, Name = "recreated by hand" };
        await w.Store.CreateAsync(again);

        var result = await w.Store.UndoCauseAsync(import);

        (await w.ReadAsync(gone.Guid!.Value))!.Name.Should().Be("recreated by hand");
        result.Conflicts.Should().ContainSingle().Which.Reason.Should().Be("deleted by the cause, and present again since");
        result.Recreated.Should().BeEmpty();
    }

    [Fact]
    public async Task A_recreated_record_has_its_masked_fields_at_their_default_and_they_are_reported()
    {
        var w = new World();
        var gone = new Company { Guid = Guid.NewGuid(), Name = "gone", Secret = "s" };
        await w.Store.CreateAsync(gone);
        var import = await InCauseAsync("RPO import", () => w.Store.DeleteAsync(gone));

        var result = await w.Store.UndoCauseAsync(import);

        var back = (await w.ReadAsync(gone.Guid!.Value))!;
        (back.Name, back.Secret).Should().Be(("gone", (string?)null));
        result.NotRestorable.Should().Equal("Secret");
    }

    [Fact]
    public async Task Another_stores_deleted_record_is_skipped_not_recreated_as_this_stores()
    {
        var w = new World();
        var notes = new AsyncEventSourcingStoreWrapper<AsyncInMemoryStore<Note>, Note>(new AsyncInMemoryStore<Note>(), w.Events);
        var note = new Note { Guid = Guid.NewGuid(), Text = "n" };
        await notes.CreateAsync(note);
        var import = await InCauseAsync("RPO import", () => notes.DeleteAsync(note));

        var companies = await w.Store.UndoCauseAsync(import);
        companies.Skipped.Should().Equal(note.Guid!.Value);
        (await w.ReadAsync(note.Guid.Value)).Should().BeNull("a note is never recreated as a company");
        EventMetadata.Read((await w.Events.ReadAsync(note.Guid.Value)).Last()).Entity.Should().Be(typeof(Note).FullName);

        (await notes.UndoCauseAsync(import)).Recreated.Should().Equal(note.Guid.Value);
    }

    [Fact]
    public void The_sync_wrapper_deletes_and_recreates_too()
    {
        var events = new AsyncStoreEventStore(new AsyncInMemoryStore<EventRecord>());
        var inner = new InMemoryStore<Company>();
        var store = new EventSourcingStoreWrapper<InMemoryStore<Company>, Company>(inner, new SyncEvents(events));
        var gone = new Company { Guid = Guid.NewGuid(), Name = "gone" };
        store.Create(gone);
        var made = new Company { Guid = Guid.NewGuid(), Name = "made" };
        EventCause import;
        using (EventCauseScope.Begin("RPO import")) { import = EventCauseScope.Current!; store.Create(made); store.Delete(gone); }

        var result = store.UndoCause(import);

        (result.Deleted, result.Recreated).Should().BeEquivalentTo((new[] { made.Guid!.Value }, new[] { gone.Guid!.Value }));
        (inner.Read(made.Guid.Value), inner.Read(gone.Guid.Value)?.Name).Should().Be(((Company?)null, "gone"));
    }

    private sealed class SyncEvents : IEventStore
    {
        private readonly IAsyncEventStore _inner;
        public SyncEvents(IAsyncEventStore inner) => _inner = inner;
        public void Append(IEvent e) => _inner.AppendAsync(e).GetAwaiter().GetResult();
        public void AppendRange(IEnumerable<IEvent> events) => _inner.AppendRangeAsync(events).GetAwaiter().GetResult();
        public IEnumerable<IEvent> Read(Guid id) => _inner.ReadAsync(id).GetAwaiter().GetResult();
        public IEnumerable<IEvent> ReadUpToVersion(Guid id, long max) => _inner.ReadUpToVersionAsync(id, max).GetAwaiter().GetResult();
        public IEnumerable<IEvent> ReadFromVersion(Guid id, long from) => _inner.ReadFromVersionAsync(id, from).GetAwaiter().GetResult();
        public long GetVersion(Guid id) => _inner.GetVersionAsync(id).GetAwaiter().GetResult();
        public IEnumerable<IEvent> ReadAllFrom(DateTime from) => _inner.ReadAllFromAsync(from).GetAwaiter().GetResult();
    }
}
