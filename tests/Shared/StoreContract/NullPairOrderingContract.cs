using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.Stores;
using FluentAssertions;
using Xunit;

namespace Birko.Tests.Shared.StoreContract;

/// <summary>
/// The row TASK-1053's contract reads: two nullable ints, a non-nullable one, and a counter a filtered update sets. No SQL
/// attribute, so the document stores can link it; a SQL provider's tests register its table
/// (<c>NullPairOrderingContract.TableName</c>).
/// </summary>
public class NullPairRow : AbstractModel
{
    public string Label { get; set; } = string.Empty;

    public int? A { get; set; }

    public int? B { get; set; }

    public int N { get; set; }

    public int Hits { get; set; }
}

/// <summary>
/// TASK-1053 — an ordering of two values read from the row (<c>x.A &gt; x.B</c>) answers what C# answers when one or both
/// are null: a lifted ordering with a null operand is <c>false</c>, so such a row never matches, and its negation does.
/// <para>
/// Before (measured live on all eleven backends, 2026-12-03): MongoDB ranks null below every value, so <c>x.A &gt; x.B</c>
/// matched the rows whose <c>B</c> is null, <c>x.A &lt; x.B</c> those whose <c>A</c> is, and <c>!(x.A &gt; x.B)</c> missed
/// them, for nullable ints, an int against a nullable one and nullable chars alike; Cosmos DB's <c>&gt;=</c> and
/// <c>&lt;=</c> matched a row where both are null. SQL, InMemory, JSON and XML were right; Elasticsearch and RavenDB
/// refuse any comparison of two fields. <c>NullOrderingFold</c> now states the C# meaning (each operand that can be null
/// is guarded) before the filter reaches a translator.
/// </para>
/// <para>Shared source, linked into each backend's test project, which supplies a fresh, empty store.</para>
/// </summary>
public abstract class NullPairOrderingContract
{
    /// <summary>The table a SQL provider's tests register for <see cref="NullPairRow"/>.</summary>
    public const string TableName = "T1053NullPairRows";

    protected virtual bool Ready() => true;

    /// <summary>A fresh, empty store of <see cref="NullPairRow"/>.</summary>
    protected abstract IAsyncBulkStore<NullPairRow> NewStore();

    /// <summary>Makes the writes so far visible to a query (Elasticsearch's refresh); nothing elsewhere.</summary>
    protected virtual Task Settle() => Task.CompletedTask;

    /// <summary>
    /// Whether the backend compares two fields of a row. Elasticsearch (SH-M126) and RavenDB (RQL compares a field with a
    /// value) refuse every such comparison; there each case must be refused, never answered.
    /// </summary>
    protected virtual bool ComparesTwoFields => true;

    private static List<NullPairRow> SeedRows() => new()
    {
        new() { Label = "greater", A = 5, B = 3, N = 5 },
        new() { Label = "less", A = 1, B = 3, N = 1 },
        new() { Label = "same", A = 3, B = 3, N = 3 },
        new() { Label = "bNull", A = 5, B = null, N = 5 },
        new() { Label = "aNull", A = null, B = 3, N = 0 },
        new() { Label = "nulls", A = null, B = null, N = 0 },
    };

    private async Task<(IAsyncBulkStore<NullPairRow> Store, List<NullPairRow> Seed)> Seeded()
    {
        var store = NewStore();
        var seed = SeedRows();
        foreach (var row in seed) await store.CreateAsync(row);
        await Settle();
        return (store, seed);
    }

    private static List<string> Labels(IEnumerable<NullPairRow> rows)
        => rows.Select(r => r.Label).OrderBy(l => l, StringComparer.Ordinal).ToList();

    private static readonly IReadOnlyDictionary<string, Expression<Func<NullPairRow, bool>>> Filters =
        new Dictionary<string, Expression<Func<NullPairRow, bool>>>
        {
            ["A > B"] = x => x.A > x.B,
            ["A >= B"] = x => x.A >= x.B,
            ["A < B"] = x => x.A < x.B,
            ["A <= B"] = x => x.A <= x.B,
            ["!(A > B)"] = x => !(x.A > x.B),
            ["!(A <= B)"] = x => !(x.A <= x.B),
            ["N > B (an int against a nullable one)"] = x => x.N > x.B,
            ["B < N"] = x => x.B < x.N,
            ["A > B || N == 0"] = x => x.A > x.B || x.N == 0,
            ["A >= B && N > 2"] = x => x.A >= x.B && x.N > 2,
        };

    public static IEnumerable<object[]> FilterNames() => Filters.Keys.Select(k => new object[] { k });

    [Theory]
    [MemberData(nameof(FilterNames))]
    public async Task Contract_an_ordering_of_two_nullable_columns_matches_what_CSharp_matches(string name)
    {
        if (!Ready()) return;
        var (store, seed) = await Seeded();
        var filter = Filters[name];

        if (!ComparesTwoFields)
        {
            await FluentActions.Awaiting(() => store.ReadAsync(filter, null, null, null)).Should().ThrowAsync<NotSupportedException>(name);
            return;
        }

        Labels(await store.ReadAsync(filter, null, null, null)).Should().Equal(Labels(seed.Where(filter.Compile())), name);
        (await store.CountAsync(filter)).Should().Be(seed.Count(filter.Compile()), name);
    }

    [Fact]
    public async Task Contract_a_filtered_update_by_two_columns_touches_no_null_row()
    {
        if (!Ready() || !ComparesTwoFields) return;
        var (store, _) = await Seeded();

        await store.UpdateAsync(x => x.A > x.B, new PropertyUpdate<NullPairRow>().Set(x => x.Hits, 1));
        await Settle();

        Labels(await store.ReadAsync(x => x.Hits == 1, null, null, null)).Should().Equal(new[] { "greater" },
            "a write must never reach a row C# would not match");
    }
}
