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
/// TASK-1165 (FEATURE-025 D13): undoing the updates one cause made, newest first; a field changed again since is left as it
/// is and reported; the undo is recorded under its own cause and can itself be undone.
/// </summary>
public class Task1165UndoUpdatesTests
{
    public class Officer : AbstractModel { public string? Name { get; set; } public string? Role { get; set; } }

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
        public int Score { get; set; }
        [EventMask] public string? Secret { get; set; }
        public List<Officer> Officers { get; set; } = new();
    }

    public class Note : Sourced { public string? Text { get; set; } }

    private sealed class World
    {
        public AsyncStoreEventStore Events { get; } = new(new AsyncInMemoryStore<EventRecord>());
        public AsyncInMemoryStore<Company> Inner { get; } = new();
        public AsyncEventSourcingStoreWrapper<AsyncInMemoryStore<Company>, Company> Store { get; }
        public World(UpdatePayload mode) => Store = new(Inner, Events, options: new EventSourcingOptions { Updates = mode });
        public async Task<Company> ReadAsync(Guid id) => (await Inner.ReadAsync(id))!;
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
    public async Task A_causes_updates_are_undone_newest_first_under_a_cause_of_their_own(UpdatePayload mode)
    {
        var w = new World(mode);
        var a = new Company { Guid = Guid.NewGuid(), Name = "a", Score = 1 };
        var b = new Company { Guid = Guid.NewGuid(), Name = "b1" };
        await w.Store.CreateAsync(a);
        await w.Store.CreateAsync(b);
        var import = await InCauseAsync("RPO import", async () =>
        {
            a.Name = "a2"; await w.Store.UpdateAsync(a);
            a.Name = "a3"; a.Score = 2; await w.Store.UpdateAsync(a);
            b.Name = "b2"; await w.Store.UpdateAsync(b);
        });

        var result = await w.Store.UndoCauseAsync(import);

        ((await w.ReadAsync(a.Guid!.Value)).Name, (await w.ReadAsync(a.Guid.Value)).Score).Should().Be(("a", 1));
        (await w.ReadAsync(b.Guid!.Value)).Name.Should().Be("b1");
        result.Changed.Should().BeEquivalentTo(new[] { a.Guid.Value, b.Guid.Value });
        result.Undone.Should().Be(4, "a's Name twice, a's Score, b's Name");
        result.Conflicts.Should().BeEmpty();

        var undo = (await w.Events.ReadAsync(a.Guid.Value)).ToList();
        undo.Should().HaveCount(4, "one event for the whole undo of a record");
        undo.Last().EventType.Should().Be("undo RPO import");
        EventMetadata.Read(undo.Last()).Cause!.Parameters["undoes"].Should().Be(import.Id.ToString());
        result.UndoCause!.Id.Should().Be(EventMetadata.Read(undo.Last()).Cause!.Id);
    }

    [Fact]
    public async Task A_field_changed_again_since_is_left_alone_and_reported()
    {
        var w = new World(UpdatePayload.Diff);
        var a = new Company { Guid = Guid.NewGuid(), Name = "a", Score = 1 };
        await w.Store.CreateAsync(a);
        var import = await InCauseAsync("RPO import", async () => { a.Name = "a2"; a.Score = 2; await w.Store.UpdateAsync(a); });
        a.Name = "edited by hand"; await w.Store.UpdateAsync(a);

        var result = await w.Store.UndoCauseAsync(import);

        var now = await w.ReadAsync(a.Guid!.Value);
        (now.Name, now.Score).Should().Be(("edited by hand", 1));
        var conflict = result.Conflicts.Should().ContainSingle().Subject;
        (conflict.AggregateGuid, conflict.Path).Should().Be((a.Guid.Value, "Name"));
        (conflict.Written?.ToString(), conflict.Current?.ToString()).Should().Be(("a2", "edited by hand"));
        result.Undone.Should().Be(1);
    }

    [Fact]
    public async Task An_undo_can_itself_be_undone()
    {
        var w = new World(UpdatePayload.Diff);
        var a = new Company { Guid = Guid.NewGuid(), Name = "a" };
        await w.Store.CreateAsync(a);
        var import = await InCauseAsync("RPO import", async () => { a.Name = "a2"; await w.Store.UpdateAsync(a); });

        var undo = await w.Store.UndoCauseAsync(import);
        (await w.ReadAsync(a.Guid!.Value)).Name.Should().Be("a");
        var redo = await w.Store.UndoCauseAsync(undo.UndoCause!);

        (await w.ReadAsync(a.Guid.Value)).Name.Should().Be("a2");
        redo.Conflicts.Should().BeEmpty();
        (await w.Events.ReadAsync(a.Guid.Value)).Last().EventType.Should().Be("undo undo RPO import");
    }

    [Fact]
    public async Task List_items_are_put_back_and_an_item_changed_since_is_a_conflict()
    {
        var w = new World(UpdatePayload.Diff);
        var ann = new Officer { Guid = Guid.NewGuid(), Name = "Ann", Role = "CEO" };
        var a = new Company { Guid = Guid.NewGuid(), Name = "a", Officers = { ann } };
        await w.Store.CreateAsync(a);
        var bob = new Officer { Guid = Guid.NewGuid(), Name = "Bob", Role = "CFO" };
        var cid = new Officer { Guid = Guid.NewGuid(), Name = "Cid", Role = "CTO" };
        var import = await InCauseAsync("RPO import", async () =>
        {
            a.Officers[0].Role = "Chair";
            a.Officers.Add(bob);
            a.Officers.Add(cid);
            await w.Store.UpdateAsync(a);
        });
        a.Officers.Single(o => o.Name == "Cid").Role = "COO"; await w.Store.UpdateAsync(a);

        var result = await w.Store.UndoCauseAsync(import);

        var officers = (await w.ReadAsync(a.Guid!.Value)).Officers;
        officers.Select(o => (o.Name, o.Role)).Should().BeEquivalentTo(new[] { ("Ann", "CEO"), ("Cid", "COO") },
            "Ann's role is put back and Bob removed; Cid changed since, so his appointment stays");
        result.Conflicts.Should().ContainSingle().Which.Path.Should().Be($"Officers[{cid.Guid}]");
    }

    [Fact]
    public async Task Masked_fields_keep_their_current_value_and_are_reported()
    {
        var w = new World(UpdatePayload.Diff);
        var a = new Company { Guid = Guid.NewGuid(), Name = "a", Secret = "s1" };
        await w.Store.CreateAsync(a);
        var import = await InCauseAsync("RPO import", async () => { a.Name = "a2"; a.Secret = "s2"; await w.Store.UpdateAsync(a); });

        var result = await w.Store.UndoCauseAsync(import);

        var now = await w.ReadAsync(a.Guid!.Value);
        (now.Name, now.Secret).Should().Be(("a", "s2"));
        result.NotRestorable.Should().Equal("Secret");
        result.Conflicts.Should().BeEmpty("a masked field is not a conflict: it cannot be put back at all");
    }

    [Fact]
    public async Task Records_of_another_store_are_skipped_and_creates_are_left_to_TASK_1166()
    {
        var w = new World(UpdatePayload.Diff);
        var notes = new AsyncEventSourcingStoreWrapper<AsyncInMemoryStore<Note>, Note>(new AsyncInMemoryStore<Note>(), w.Events,
            options: new EventSourcingOptions { Updates = UpdatePayload.Diff });
        var note = new Note { Guid = Guid.NewGuid(), Text = "n1" };
        await notes.CreateAsync(note);
        Company? created = null;
        var import = await InCauseAsync("RPO import", async () =>
        {
            note.Text = "n2"; await notes.UpdateAsync(note);
            created = new Company { Guid = Guid.NewGuid(), Name = "new" };
            await w.Store.CreateAsync(created);
        });

        var result = await w.Store.UndoCauseAsync(import);

        result.Skipped.Should().Equal(note.Guid!.Value);
        (await w.Inner.ReadAsync(created!.Guid!.Value)).Should().NotBeNull("undoing a create is TASK-1166's");
        (await notes.UndoCauseAsync(import)).Changed.Should().Equal(note.Guid.Value);
    }

    [Fact]
    public void The_sync_wrapper_undoes_too()
    {
        var events = new AsyncStoreEventStore(new AsyncInMemoryStore<EventRecord>());
        var sync = new SyncEvents(events);
        var inner = new InMemoryStore<Company>();
        var store = new EventSourcingStoreWrapper<InMemoryStore<Company>, Company>(inner, sync, options: new EventSourcingOptions { Updates = UpdatePayload.Diff });
        var a = new Company { Guid = Guid.NewGuid(), Name = "a" };
        store.Create(a);
        EventCause import;
        using (EventCauseScope.Begin("RPO import")) { import = EventCauseScope.Current!; a.Name = "a2"; store.Update(a); }

        store.UndoCause(import).Changed.Should().Equal(a.Guid!.Value);
        inner.Read(a.Guid.Value)!.Name.Should().Be("a");
    }

    [Fact]
    public void A_cause_with_no_id_is_refused()
    {
        var w = new World(UpdatePayload.Diff);
        var undo = () => w.Store.UndoCauseAsync(new EventCause { Name = "RPO import" });
        undo.Should().ThrowAsync<InvalidOperationException>().WithMessage("*TASK-1164*").GetAwaiter().GetResult();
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
