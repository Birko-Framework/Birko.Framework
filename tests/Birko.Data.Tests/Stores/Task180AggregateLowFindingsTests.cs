using System; using System.Collections.Generic; using System.Linq; using System.Threading; using System.Threading.Tasks; using FluentAssertions; using Xunit;
using Birko.Data.Models; using Birko.Data.Stores;
namespace Birko.Data.Tests.Stores;
/// <summary>TASK-180: low spec-harvest findings in the shared aggregation helpers (verdicts in SPEC-HARVEST-FINDINGS-2026-07-30.md).</summary>
public class Task180AggregateLowFindingsTests
{
    public class Reading : AbstractModel { public DateTime Timestamp { get; set; } public double Value { get; set; } public string Area { get; set; } = ""; }
    private static AggregateQuery<Reading> CountByArea() => new()
    {
        GroupByFields = new[] { nameof(Reading.Area) },
        Aggregates = new[] { new AggregateField(AggregateFunction.Count, nameof(Reading.Guid)) },
    };
    private static List<Reading> Rows() => new() { new() { Guid = Guid.NewGuid(), Area = "a" }, new() { Guid = Guid.NewGuid(), Area = "b" } };

    [Fact] // SH-L347
    public void An_unbucketed_row_has_no_bucket_time()
        => AggregateHelper.LinqAggregate(Rows(), CountByArea()).First().GetBucketTime().Should().BeNull();

    [Fact] // SH-L348
    public async Task A_cancelled_token_is_observed()
    {
        using var cts = new CancellationTokenSource(); cts.Cancel();
        await ((Func<Task>)(() => AggregateHelper.LinqAggregateAsync(Rows(), CountByArea(), cts.Token))).Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact] // SH-L349
    public void A_zero_bucket_is_refused_by_name()
        => ((Action)(() => AggregateMath.TruncateToBucket(DateTime.UtcNow, 0))).Should().Throw<ArgumentOutOfRangeException>().WithParameterName("bucketTicks");

    [Fact] // SH-L350
    public void A_negative_limit_or_offset_is_refused_and_a_zero_limit_is_no_rows()
    {
        var rows = AggregateHelper.LinqAggregate(Rows(), CountByArea()).ToList();
        ((Action)(() => AggregateHelper.ApplyOrderingAndPaging(rows, null, -1, null))).Should().Throw<ArgumentOutOfRangeException>().WithParameterName("offset");
        ((Action)(() => AggregateHelper.ApplyOrderingAndPaging(rows, null, null, -1))).Should().Throw<ArgumentOutOfRangeException>().WithParameterName("limit");
        AggregateHelper.ApplyOrderingAndPaging(rows, null, null, 0).Should().BeEmpty();
    }

    [Fact] // SH-L351
    public void An_interval_the_parser_cannot_read_is_refused_rather_than_passed_to_SQL()
    {
        ((Action)(() => TimeIntervalParser.ToSqlInterval("1 day'; DROP TABLE x; --"))).Should().Throw<ArgumentException>().WithParameterName("interval");
        TimeIntervalParser.ToSqlInterval("1 hour").Should().Be("1 hours");
    }

    [Fact] // SH-L352
    public void A_repeated_sort_property_keeps_its_first_direction()
    {
        var order = OrderBy<Reading>.By(r => r.Value).ThenByDescending(r => r.Value).ThenBy(r => r.Area);
        order.ToDictionary().Should().Equal(new Dictionary<string, bool> { ["Value"] = false, ["Area"] = false });
    }
}
