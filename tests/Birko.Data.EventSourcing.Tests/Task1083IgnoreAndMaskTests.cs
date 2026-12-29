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
/// TASK-1083 (FEATURE-025 D9): a field left out of every event, or recorded only as changed without its values, by an
/// attribute on the model or by the same lists given where the store is wrapped; for full, diff and snapshot payloads.
/// </summary>
public class Task1083IgnoreAndMaskTests
{
    public sealed class Contact
    {
        public string? Name { get; set; }
        [EventMask] public string? Phone { get; set; }
    }

    public sealed class Member : AbstractModel
    {
        public string? Role { get; set; }
        [EventIgnore] public string? Email { get; set; }
    }

    /// <summary>Annotated: the attribute form.</summary>
    public class Account : AbstractModel, IEventSourced
    {
        public string? Login { get; set; }
        [EventMask] public string? PasswordHash { get; set; }
        [EventIgnore] public string? Session { get; set; }
        public Contact? Contact { get; set; }
        public List<Member> Members { get; set; } = new();
        public long Version { get; set; }
        public void ApplyEvent(IEvent @event) { }
        public IEvent[] GetUncommittedEvents() => Array.Empty<IEvent>();
        public void MarkEventsAsCommitted() { }
        public void LoadFromEvents(IEnumerable<IEvent> events) { }
    }

    /// <summary>The same shape with no attributes: a model that cannot be annotated, configured by lists.</summary>
    public class PlainContact { public string? Name { get; set; } public string? Phone { get; set; } }
    public class PlainMember : AbstractModel { public string? Role { get; set; } public string? Email { get; set; } }
    public class PlainAccount : AbstractModel, IEventSourced
    {
        public string? Login { get; set; }
        public string? PasswordHash { get; set; }
        public string? Session { get; set; }
        public PlainContact? Contact { get; set; }
        public List<PlainMember> Members { get; set; } = new();
        public long Version { get; set; }
        public void ApplyEvent(IEvent @event) { }
        public IEvent[] GetUncommittedEvents() => Array.Empty<IEvent>();
        public void MarkEventsAsCommitted() { }
        public void LoadFromEvents(IEnumerable<IEvent> events) { }
    }

    private static readonly EventSourcingOptions Lists = new()
    {
        Ignore = new[] { "Session", "Members.Email" },
        Mask = new[] { "PasswordHash", "Contact.Phone" },
    };

    private readonly EntityDiffer _differ = new();
    private readonly SystemJsonSerializer _json = new();

    private static Account Sample() => new()
    {
        Guid = Guid.NewGuid(),
        Login = "ann",
        PasswordHash = "HASH-1",
        Session = "SESSION-1",
        Contact = new Contact { Name = "Ann", Phone = "+421-1" },
        Members = { new Member { Guid = Guid.NewGuid(), Role = "owner", Email = "ann@example.com" } },
    };

    [Fact]
    public void The_policy_comes_from_attributes_at_any_depth_and_from_lists_resolved_against_the_model()
    {
        var annotated = EventFieldPolicy.For(typeof(Account));
        annotated.Ignored.Should().BeEquivalentTo("Session", "Members.Email");
        annotated.Masked.Should().BeEquivalentTo("PasswordHash", "Contact.Phone");
        var listed = EventFieldPolicy.For(typeof(PlainAccount), Lists.Ignore, Lists.Mask);
        (listed.Ignored, listed.Masked).Should().BeEquivalentTo((annotated.Ignored, annotated.Masked), "the lists behave as the attributes");

        var unknown = () => EventFieldPolicy.For(typeof(PlainAccount), new[] { "Contact.Fax" });
        unknown.Should().Throw<ArgumentException>().WithMessage("*Contact.Fax*names no property*TASK-1083*");
        var both = () => EventFieldPolicy.For(typeof(PlainAccount), new[] { "Login" }, new[] { "Login" });
        both.Should().Throw<ArgumentException>().WithMessage("*both ignored and masked*");
        EventFieldPolicy.For(typeof(Contact).Assembly.GetType(typeof(Task1081EntityDifferTests.Company).FullName!)!).IsEmpty.Should().BeTrue();
    }

    [Fact]
    public void An_ignored_field_never_appears_in_a_diff_and_a_masked_one_appears_as_changed_with_no_values()
    {
        var policy = EventFieldPolicy.For(typeof(Account));
        var before = Sample();
        var after = _json.Deserialize<Account>(_json.Serialize(before))!;
        after.Session = "SESSION-2";
        after.PasswordHash = "HASH-2";
        after.Contact!.Phone = "+421-2";
        after.Members[0].Email = "new@example.com";
        after.Members[0].Role = "admin";

        var diff = _differ.Compute(before, after, policy);
        diff.Changes.Select(c => c.ToString()).Should().BeEquivalentTo(
            "PasswordHash Set", "Contact.Phone Set", $"Members[{before.Members[0].Guid}].Role Set");
        diff.Changes.Where(c => c.Masked).Should().HaveCount(2).And.OnlyContain(c => c.OldValue == null && c.NewValue == null);
        _json.Serialize(diff).Should().NotContainAny("HASH-", "SESSION-", "+421-", "@example.com");

        // A rebuild starts from the redacted full payload and applies the diffs: the masked and ignored fields stay at
        // their defaults (the documented limit, also for undo), and everything else follows.
        var applied = _differ.Apply(policy.Redact(before, _json), diff);
        (applied.PasswordHash, applied.Session, applied.Contact!.Phone, applied.Members[0].Email).Should().Be((null, null, null, null));
        applied.Members[0].Role.Should().Be("admin");
        applied.Contact.Name.Should().Be("Ann");
    }

    [Fact]
    public void Whole_values_a_diff_carries_are_redacted_too()
    {
        var policy = EventFieldPolicy.For(typeof(Account));
        var before = Sample();
        before.Contact = null;
        var after = _json.Deserialize<Account>(_json.Serialize(before))!;
        after.Contact = new Contact { Name = "Ann", Phone = "+421-9" };
        after.Members.Add(new Member { Guid = Guid.NewGuid(), Role = "viewer", Email = "bob@example.com" });

        var diff = _differ.Compute(before, after, policy);
        diff.Changes.Select(c => c.Kind).Should().BeEquivalentTo(new[] { FieldChangeKind.Set, FieldChangeKind.ItemAdded });
        _json.Serialize(diff).Should().NotContainAny("+421-9", "bob@example.com");
        _json.Serialize(diff).Should().Contain("viewer", "only the ignored and masked fields are cleared");
        after.Contact.Phone.Should().Be("+421-9", "the entity itself is not touched");
    }

    [Fact]
    public async Task A_full_payload_carries_neither_an_ignored_nor_a_masked_value_by_attribute_or_by_list()
    {
        var events = new AsyncStoreEventStore(new AsyncInMemoryStore<EventRecord>());
        var annotated = new AsyncEventSourcingStoreWrapper<AsyncInMemoryStore<Account>, Account>(new AsyncInMemoryStore<Account>(), events);
        var account = Sample();
        await annotated.CreateAsync(account);

        var plain = new AsyncEventSourcingStoreWrapper<AsyncInMemoryStore<PlainAccount>, PlainAccount>(new AsyncInMemoryStore<PlainAccount>(), events, options: Lists);
        var other = new PlainAccount
        {
            Guid = Guid.NewGuid(), Login = "bob", PasswordHash = "HASH-1", Session = "SESSION-1",
            Contact = new PlainContact { Name = "Bob", Phone = "+421-1" },
            Members = { new PlainMember { Guid = Guid.NewGuid(), Role = "owner", Email = "bob@example.com" } },
        };
        await plain.CreateAsync(other);

        foreach (var id in new[] { account.Guid!.Value, other.Guid!.Value })
        {
            var data = (await events.ReadAsync(id)).Single().EventData;
            data.Should().NotContainAny(new[] { "HASH-1", "SESSION-1", "+421-1", "@example.com" }, "neither value reaches the event");
            data.Should().Contain("owner", "the other fields are recorded");
        }
        account.PasswordHash.Should().Be("HASH-1", "the stored entity keeps its values; only the event leaves them out");

        var wrong = () => new AsyncEventSourcingStoreWrapper<AsyncInMemoryStore<PlainAccount>, PlainAccount>(
            new AsyncInMemoryStore<PlainAccount>(), events, options: new EventSourcingOptions { Mask = new[] { "Pasword" } });
        wrong.Should().Throw<ArgumentException>("a listed path is checked where the store is wrapped").WithMessage("*Pasword*");
    }
}
