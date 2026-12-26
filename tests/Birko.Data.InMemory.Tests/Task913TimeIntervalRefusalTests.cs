using System;
using System.Collections.Generic;
using Birko.Data.Models;
using Birko.Data.Stores;
using FluentAssertions;
using Xunit;

namespace Birko.Data.InMemory.Tests;

/// <summary>
/// TASK-913: an unreadable time bucket interval (<c>"1h"</c>) is refused with a message naming the forms the parser reads.
/// It said only "is not a positive interval", which reads as a value error for a syntax one. One producer
/// (<see cref="TimeIntervalParser.Refusal"/>) for every aggregation that buckets by time.
/// </summary>
public class Task913TimeIntervalRefusalTests
{
    public class Row : AbstractModel
    {
        public DateTime T { get; set; }
        public int Amount { get; set; }
    }

    [Theory]
    [InlineData("1h")]
    [InlineData("bogus")]
    [InlineData("0 seconds")]
    public void An_unreadable_interval_names_the_forms_the_parser_reads(string interval)
        => FluentActions.Invoking(() => AggregateHelper.LinqAggregate(new List<Row>(), new AggregateQuery<Row>
            {
                TimeColumn = "T",
                TimeBucketInterval = interval,
                Aggregates = new[] { new AggregateField(AggregateFunction.Count, "Amount", "n") },
            }))
            .Should().Throw<ArgumentException>().WithMessage($"*'{interval}'*\"1 hour\"*");
}
