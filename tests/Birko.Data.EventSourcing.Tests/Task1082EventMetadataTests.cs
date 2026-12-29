using System;
using Birko.Data.EventSourcing.Events;
using FluentAssertions;
using Xunit;

namespace Birko.Data.EventSourcing.Tests;

/// <summary>
/// TASK-1082 (FEATURE-025 D7, D11): the one metadata shape, its writer and its reader. The store round trip is in the shared
/// <c>EventStoreContract</c> (in-memory, SQLite, and the document stores when live).
/// </summary>
public class Task1082EventMetadataTests
{
    private static DomainEvent Event(string type, string? metadata) => new(Guid.NewGuid(), 3, type, "{}") { Metadata = metadata };

    [Fact]
    public void The_writer_has_one_fixed_JSON_format()
    {
        EventMetadata.Write(new EventMetadata { Payload = EventPayloadKind.Snapshot, Operation = EventOperation.Updated })
            .Should().Be("{\"payload\":\"snapshot\",\"operation\":\"updated\"}", "camelCase, enums as text, no null cause");
        EventMetadata.Write(new EventMetadata
        {
            Payload = EventPayloadKind.Diff,
            Operation = EventOperation.Deleted,
            Cause = new EventCause { Name = "change name", Parameters = { ["to"] = "Acme" } },
        }).Should().Be("{\"payload\":\"diff\",\"operation\":\"deleted\",\"cause\":{\"name\":\"change name\",\"parameters\":{\"to\":\"Acme\"},\"context\":{}}}");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void An_event_without_metadata_is_a_full_entity_whose_operation_is_its_type(string? metadata)
    {
        var read = EventMetadata.Read(Event("Updated", metadata));
        (read.Payload, read.Operation, read.Cause).Should().Be((EventPayloadKind.Full, EventOperation.Updated, (EventCause?)null));
        EventMetadata.Read(Event("Created", metadata)).Operation.Should().Be(EventOperation.Created);
        EventMetadata.Read(Event("Deleted", metadata)).Operation.Should().Be(EventOperation.Deleted);
        EventMetadata.Read(Event("Renamed", metadata)).Operation.Should().BeNull("a consumer's own event type names no operation");
    }

    [Fact]
    public void Written_metadata_reads_back_and_fields_it_does_not_know_are_ignored()
    {
        var read = EventMetadata.Read(Event("RPO import", "{\"payload\":\"diff\",\"operation\":\"created\",\"later\":1}"));
        (read.Payload, read.Operation).Should().Be((EventPayloadKind.Diff, EventOperation.Created));
    }

    [Theory]
    [InlineData("{\"by\":\"test\"}")]
    [InlineData("free text")]
    [InlineData("[1,2]")]
    [InlineData("{\"payload\":\"partial\"}")]
    [InlineData("{\"payload\":2}")]
    public void Metadata_that_is_not_this_shape_is_refused_by_name(string metadata)
    {
        var act = () => EventMetadata.Read(Event("Updated", metadata));
        act.Should().Throw<FormatException>().WithMessage("*is not Birko event metadata*TASK-1082*");
    }
}
