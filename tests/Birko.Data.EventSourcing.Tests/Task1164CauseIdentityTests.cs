using System;
using System.Collections.Generic;
using System.Linq;
using Birko.Data.EventSourcing.Events;
using Birko.Time;
using FluentAssertions;
using Xunit;

namespace Birko.Data.EventSourcing.Tests;

/// <summary>
/// TASK-1164 (FEATURE-025 D13, the prefactor of undo): every cause run has an id and a start time, recorded in event metadata,
/// so two runs of one name are told apart; a cause recorded before then has neither and cannot be read back by id.
/// The store-side reader is in the shared event-store contract.
/// </summary>
public class Task1164CauseIdentityTests
{
    private sealed class FixedClock : IDateTimeProvider
    {
        public DateTime UtcNow { get; init; }
        public DateTimeOffset OffsetUtcNow => new(UtcNow);
        public DateOnly Today => DateOnly.FromDateTime(UtcNow);
    }

    [Fact]
    public void Every_run_gets_its_own_id_and_start_time_and_nested_causes_keep_theirs()
    {
        EventCause outer, inner, again;
        using (EventCauseScope.Begin("RPO import"))
        {
            outer = EventCauseScope.Current!;
            using (EventCauseScope.Begin("RPO import")) inner = EventCauseScope.Current!;
            EventCauseScope.Current.Should().BeSameAs(outer);
        }
        using (EventCauseScope.Begin("RPO import")) again = EventCauseScope.Current!;

        new[] { outer.Id, inner.Id, again.Id }.Should().OnlyHaveUniqueItems().And.NotContainNulls();
        outer.StartedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void A_caller_can_name_the_id_and_the_clock_but_not_an_empty_id()
    {
        var id = Guid.NewGuid();
        var at = new DateTime(2026, 12, 29, 8, 0, 0, DateTimeKind.Utc);
        using (EventCauseScope.Begin("RPO import", id: id, clock: new FixedClock { UtcNow = at }))
            (EventCauseScope.Current!.Id, EventCauseScope.Current.StartedAt).Should().Be((id, at));

        var empty = () => EventCauseScope.Begin("RPO import", id: Guid.Empty);
        empty.Should().Throw<ArgumentException>().WithMessage("*TASK-1164*");
    }

    [Fact]
    public void Id_and_start_time_are_recorded_in_metadata_and_an_older_cause_reads_without_them()
    {
        DomainEvent stamped;
        EventCause cause;
        using (EventCauseScope.Begin("RPO import"))
        {
            cause = EventCauseScope.Current!;
            stamped = EventCauseScope.Stamp(new DomainEvent(Guid.NewGuid(), 1, "Updated", "{}"), EventPayloadKind.Diff, EventOperation.Updated);
        }
        var read = EventMetadata.Read(stamped).Cause!;
        (read.Id, read.StartedAt).Should().Be((cause.Id, cause.StartedAt));

        var older = EventMetadata.Read("{\"payload\":\"diff\",\"operation\":\"updated\",\"cause\":{\"name\":\"RPO import\"}}", "RPO import", "test").Cause!;
        (older.Id, older.StartedAt).Should().Be(((Guid?)null, (DateTime?)null));
        var byId = () => new Stores.AsyncStoreEventStore(new Birko.Data.InMemory.Stores.AsyncInMemoryStore<Models.EventRecord>()).ReadCauseAsync(older);
        byId.Should().ThrowAsync<InvalidOperationException>().WithMessage("*before causes had them*TASK-1164*").GetAwaiter().GetResult();
    }
}
