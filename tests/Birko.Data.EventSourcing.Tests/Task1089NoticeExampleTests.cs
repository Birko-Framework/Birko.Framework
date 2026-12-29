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
/// TASK-1089 (FEATURE-025 D5): the documented example (Birko.Data.EventSourcing README, docs/event-sourcing.md) of a
/// consumer rule turning a generic diff into typed notices, kept here verbatim so the documentation cannot drift from the API.
/// </summary>
public class Task1089NoticeExampleTests
{
    public class Officer : AbstractModel { public string? Name { get; set; } public string? Role { get; set; } }

    public class Company : AbstractModel, IEventSourced
    {
        public string? Name { get; set; }
        [EventMask] public string? PasswordHash { get; set; }
        public List<Officer> Officers { get; set; } = new();
        public long Version { get; set; }
        public void ApplyEvent(IEvent @event) { }
        public IEvent[] GetUncommittedEvents() => Array.Empty<IEvent>();
        public void MarkEventsAsCommitted() { }
        public void LoadFromEvents(IEnumerable<IEvent> events) { }
    }

    private readonly SystemJsonSerializer serializer = new();

    // ── The documented example, verbatim ──
    IEnumerable<string> Notices(IEvent e)
    {
        if (EventMetadata.Read(e).Payload != EventPayloadKind.Diff) yield break;
        var diff = serializer.Deserialize<EntityDiff>(e.EventData)!;
        foreach (var change in diff.Changes)
        {
            if (change.Path is ["Name"]) yield return $"name changed from {change.OldValue} to {change.NewValue}";
            else if (change.Path is ["Officers"] && change.Kind == FieldChangeKind.ItemAdded) yield return "officer appointed";
            else if (change.Path is ["Officers", _, "Role"]) yield return "officer's role changed";
            else if (change.Masked) yield return $"{string.Join(".", change.Path)} changed";   // no values: masked
        }
    }

    [Fact]
    public async Task The_documented_rule_turns_diffs_into_notices()
    {
        var events = new AsyncStoreEventStore(new AsyncInMemoryStore<EventRecord>());
        var store = new AsyncEventSourcingStoreWrapper<AsyncInMemoryStore<Company>, Company>(new AsyncInMemoryStore<Company>(), events,
            options: new EventSourcingOptions { Updates = UpdatePayload.Diff });
        var company = new Company { Guid = Guid.NewGuid(), Name = "Acme", PasswordHash = "h1", Officers = { new Officer { Guid = Guid.NewGuid(), Name = "Ann", Role = "CEO" } } };
        await store.CreateAsync(company);

        company.Name = "Acme Ltd";
        company.PasswordHash = "h2";
        company.Officers[0].Role = "Chair";
        company.Officers.Add(new Officer { Guid = Guid.NewGuid(), Name = "Bob", Role = "CFO" });
        await store.UpdateAsync(company);

        var history = (await events.ReadAsync(company.Guid!.Value)).ToList();
        Notices(history[0]).Should().BeEmpty("a create is a full event");
        Notices(history[1]).Should().BeEquivalentTo(
            "name changed from Acme to Acme Ltd", "PasswordHash changed", "officer's role changed", "officer appointed");
    }
}
