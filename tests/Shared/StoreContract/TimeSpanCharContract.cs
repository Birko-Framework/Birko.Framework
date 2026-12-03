using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.SQL.Attributes;
using Birko.Data.Stores;
using FluentAssertions;
using Xunit;

namespace Birko.Tests.Shared.StoreContract;

/// <summary>The row TASK-150's contract reads: a TimeSpan, a nullable one, and a nullable char.</summary>
[Table("T150Spans")]
public class TimeSpanCharRow : AbstractModel
{
    public string Label { get; set; } = string.Empty;
    public TimeSpan Span { get; set; }
    public TimeSpan? OptSpan { get; set; }
    public char? Initial { get; set; }
}

/// <summary>
/// TASK-150 — a <see cref="TimeSpan"/> is stored as BIGINT ticks (the user's decision) and a <c>char?</c> as a one-character
/// column, on every SQL provider: they round-trip exactly (negative, past 24 hours, sub-millisecond, null), and a filter,
/// an ordering, a list and a <c>PropertyUpdate</c> set on them answer what C# answers. Before, both failed table load.
/// <para>Shared source, linked into each SQL provider's test project, which supplies a fresh, empty store.</para>
/// </summary>
public abstract class TimeSpanCharContract
{
    protected virtual bool Ready() => true;

    /// <summary>A fresh, empty store of <see cref="TimeSpanCharRow"/>.</summary>
    protected abstract IAsyncBulkStore<TimeSpanCharRow> NewStore();

    private static readonly TimeSpan OneHour = TimeSpan.FromHours(1);

    private static List<TimeSpanCharRow> SeedRows() => new()
    {
        new() { Guid = Guid.NewGuid(), Label = "zero", Span = TimeSpan.Zero, OptSpan = null, Initial = null },
        new() { Guid = Guid.NewGuid(), Label = "negative", Span = TimeSpan.FromMinutes(-90), OptSpan = TimeSpan.FromSeconds(-1), Initial = 'n' },
        new() { Guid = Guid.NewGuid(), Label = "ticks", Span = TimeSpan.FromTicks(1234567), OptSpan = TimeSpan.FromTicks(1), Initial = 'T' },
        new() { Guid = Guid.NewGuid(), Label = "hour", Span = OneHour, OptSpan = OneHour, Initial = 'h' },
        new() { Guid = Guid.NewGuid(), Label = "days", Span = TimeSpan.FromDays(40) + TimeSpan.FromTicks(7), OptSpan = TimeSpan.FromDays(1000), Initial = 'ž' },
        new() { Guid = Guid.NewGuid(), Label = "max", Span = TimeSpan.MaxValue, OptSpan = TimeSpan.MinValue, Initial = ' ' },
    };

    private async Task<(IAsyncBulkStore<TimeSpanCharRow> Store, List<TimeSpanCharRow> Seed)> Seeded()
    {
        var store = NewStore();
        var seed = SeedRows();
        await store.CreateAsync(seed);
        return (store, seed);
    }

    private static List<string> Labels(IEnumerable<TimeSpanCharRow> rows) => rows.Select(r => r.Label).OrderBy(l => l, StringComparer.Ordinal).ToList();

    [Fact]
    public async Task Contract_TimeSpan_and_nullable_char_round_trip_exactly()
    {
        if (!Ready()) return;
        var (store, seed) = await Seeded();

        var read = (await store.ReadAsync(x => x.Span >= TimeSpan.MinValue, null, null, null)).ToDictionary(r => r.Label);
        read.Should().HaveCount(seed.Count);
        foreach (var row in seed)
        {
            read[row.Label].Span.Should().Be(row.Span, $"'{row.Label}' Span");
            read[row.Label].OptSpan.Should().Be(row.OptSpan, $"'{row.Label}' OptSpan");
            read[row.Label].Initial.Should().Be(row.Initial, $"'{row.Label}' Initial");
        }
    }

    public static IEnumerable<object[]> FilterNames => Filters.Keys.Select(k => new object[] { k });

    private static readonly TimeSpan[] SomeSpans = { OneHour, TimeSpan.Zero, TimeSpan.FromMinutes(5) };

    private static readonly IReadOnlyDictionary<string, Expression<Func<TimeSpanCharRow, bool>>> Filters =
        new Dictionary<string, Expression<Func<TimeSpanCharRow, bool>>>
        {
            ["Span > 1 hour"] = x => x.Span > OneHour,
            ["Span <= 0"] = x => x.Span <= TimeSpan.Zero,
            ["Span == 1 hour"] = x => x.Span == OneHour,
            ["OptSpan == null"] = x => x.OptSpan == null,
            ["OptSpan < 1 hour"] = x => x.OptSpan < OneHour,
            ["OptSpan != 1 hour"] = x => x.OptSpan != OneHour,
            ["{1h, 0, 5m}.Contains(Span)"] = x => SomeSpans.Contains(x.Span),
            ["Initial == null"] = x => x.Initial == null,
            // TASK-1025: a char equality is narrowed back from the compiler's int comparison; CharFilterContract covers the rest.
            ["Initial == 'ž'"] = x => x.Initial == 'ž',
            ["Initial == 't' (only 'T' is stored)"] = x => x.Initial == 't',
        };

    [Theory]
    [MemberData(nameof(FilterNames))]
    public async Task Contract_a_filter_matches_what_CSharp_matches(string name)
    {
        if (!Ready()) return;
        var (store, seed) = await Seeded();
        var filter = Filters[name];

        Labels(await store.ReadAsync(filter, null, null, null)).Should().Equal(Labels(seed.Where(filter.Compile())), name);
        (await store.CountAsync(filter)).Should().Be(seed.Count(filter.Compile()), name);
    }

    [Fact]
    public async Task Contract_an_ordering_by_TimeSpan_is_the_TimeSpan_order()
    {
        if (!Ready()) return;
        var (store, seed) = await Seeded();

        var ordered = await store.ReadAsync(x => x.Span >= TimeSpan.MinValue, OrderBy<TimeSpanCharRow>.By(x => x.Span), null, null);
        ordered.Select(r => r.Label).Should().Equal(seed.OrderBy(r => r.Span).Select(r => r.Label));
    }

    [Fact]
    public async Task Contract_a_PropertyUpdate_sets_a_TimeSpan_and_a_char()
    {
        if (!Ready()) return;
        var (store, _) = await Seeded();
        var span = TimeSpan.FromHours(30) + TimeSpan.FromTicks(3);

        await store.UpdateAsync(x => x.Label == "hour",
            new PropertyUpdate<TimeSpanCharRow>().Set(x => x.Span, span).Set(x => x.OptSpan, null).Set(x => x.Initial, 'Q'));

        var after = (await store.ReadAsync(x => x.Label == "hour", null, null, null)).Single();
        after.Span.Should().Be(span);
        after.OptSpan.Should().BeNull();
        after.Initial.Should().Be('Q');
        (await store.CountAsync(x => x.Span == span)).Should().Be(1, "the filter binds ticks, as the update stored them");
    }
}
