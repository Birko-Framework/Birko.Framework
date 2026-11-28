using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.SQL.Attributes;
using Birko.Data.Stores;
using FluentAssertions;
using Xunit;

namespace Birko.Tests.Shared.StoreContract;

/// <summary>The row TASK-268's contract reads: a time of day and an optional one.</summary>
[Table("T268Times")]
public class TimeOnlyRow : AbstractModel
{
    public string Label { get; set; } = string.Empty;
    public TimeOnly At { get; set; }
    public TimeOnly? Until { get; set; }
}

/// <summary>
/// TASK-268 — a <see cref="TimeOnly"/> column (fixed-width <c>HH:mm:ss</c> text, declared 8 characters on the server
/// providers) orders and compares as the <see cref="TimeOnly"/> does, live. The fixed width is what makes text order
/// time order: <c>09:05:00</c> sorts before <c>10:00:00</c>.
/// <para>Shared source, linked into each SQL provider's test project, which supplies a fresh, empty store.</para>
/// </summary>
public abstract class TimeOnlyOrderContract
{
    protected virtual bool Ready() => true;

    protected abstract IAsyncBulkStore<TimeOnlyRow> NewStore();

    private static List<TimeOnlyRow> SeedRows() => new()
    {
        new() { Guid = Guid.NewGuid(), Label = "late", At = new TimeOnly(23, 59, 59), Until = null },
        new() { Guid = Guid.NewGuid(), Label = "ten", At = new TimeOnly(10, 0, 0), Until = new TimeOnly(12, 0) },
        new() { Guid = Guid.NewGuid(), Label = "nine-oh-five", At = new TimeOnly(9, 5, 0), Until = new TimeOnly(9, 30) },
        new() { Guid = Guid.NewGuid(), Label = "midnight", At = TimeOnly.MinValue, Until = new TimeOnly(1, 0) },
        new() { Guid = Guid.NewGuid(), Label = "noon", At = new TimeOnly(12, 0, 0), Until = null },
    };

    [Fact]
    public async Task Contract_TimeOnly_orders_and_compares_as_TimeOnly()
    {
        if (!Ready()) return;
        var store = NewStore();
        var seed = SeedRows();
        await store.CreateAsync(seed);

        var ordered = await store.ReadAsync(x => x.At >= TimeOnly.MinValue, OrderBy<TimeOnlyRow>.By(x => x.At), null, null);
        ordered.Select(r => r.Label).Should().Equal(seed.OrderBy(r => r.At).Select(r => r.Label));

        var ten = new TimeOnly(10, 0);
        (await store.ReadAsync(x => x.At < ten, null, null, null)).Select(r => r.Label).OrderBy(l => l)
            .Should().Equal(seed.Where(r => r.At < ten).Select(r => r.Label).OrderBy(l => l));
        (await store.CountAsync(x => x.Until > new TimeOnly(9, 0))).Should().Be(seed.Count(r => r.Until > new TimeOnly(9, 0)));

        var read = (await store.ReadAsync(x => x.At >= TimeOnly.MinValue, null, null, null)).ToDictionary(r => r.Label);
        foreach (var row in seed)
        {
            read[row.Label].At.Should().Be(row.At);
            read[row.Label].Until.Should().Be(row.Until);
        }
    }
}
