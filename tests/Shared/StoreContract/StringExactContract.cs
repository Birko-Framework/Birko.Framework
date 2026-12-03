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
/// The row TASK-1054's contract reads: a string and a counter a filtered update sets. No SQL attribute, so the document
/// stores can link it; a SQL provider's tests register its table (<c>StringExactContract.TableName</c>).
/// </summary>
public class StringExactRow : AbstractModel
{
    public string Label { get; set; } = string.Empty;

    public string Code { get; set; } = string.Empty;

    public int Hits { get; set; }
}

/// <summary>
/// TASK-1054 — a string equality answers what C# answers on every backend: exactly, so <c>"abc"</c> never matches
/// <c>"ABC"</c>, <c>"cafe"</c> never <c>"café"</c>, and <c>"abc"</c> never <c>"abc "</c>.
/// <para>
/// Before (measured on all eleven backends, 2026-12-03): every backend but RavenDB was exact; RavenDB compares text
/// ignoring case unless the query asks for exact matching, so <c>x.Code == "abc"</c> also matched <c>ABC</c>, <c>!=</c>
/// missed it and a list's <c>Contains</c> matched it. <c>StringEqualityContract</c> ran on the SQL providers only, so nothing
/// caught it. The user's decision: exact, as C#, on RavenDB too (every query through <c>RavenFilterRewriter.Apply</c>).
/// </para>
/// <para>Shared source, linked into each backend's test project, which supplies a fresh, empty store.</para>
/// </summary>
public abstract class StringExactContract
{
    /// <summary>The table a SQL provider's tests register for <see cref="StringExactRow"/>.</summary>
    public const string TableName = "T1054StringExactRows";

    protected virtual bool Ready() => true;

    /// <summary>A fresh, empty store of <see cref="StringExactRow"/>.</summary>
    protected abstract IAsyncBulkStore<StringExactRow> NewStore();

    /// <summary>Makes the writes so far visible to a query (Elasticsearch's refresh); nothing elsewhere.</summary>
    protected virtual Task Settle() => Task.CompletedTask;

    private static List<StringExactRow> SeedRows() => new()
    {
        new() { Label = "lower", Code = "abc" },
        new() { Label = "upper", Code = "ABC" },
        new() { Label = "space", Code = "abc " },
        new() { Label = "cafe", Code = "cafe" },
        new() { Label = "café", Code = "café" },
        new() { Label = "CAFÉ", Code = "CAFÉ" },
    };

    private async Task<(IAsyncBulkStore<StringExactRow> Store, List<StringExactRow> Seed)> Seeded()
    {
        var store = NewStore();
        var seed = SeedRows();
        foreach (var row in seed) await store.CreateAsync(row);
        await Settle();
        return (store, seed);
    }

    private static List<string> Labels(IEnumerable<StringExactRow> rows)
        => rows.Select(r => r.Label).OrderBy(l => l, StringComparer.Ordinal).ToList();

    private static readonly string CapturedCafe = "café";
    private static readonly string[] LowerAbc = { "abc" };
    private static readonly string[] Cafes = { "cafe", "CAFÉ" };

    private static readonly IReadOnlyDictionary<string, Expression<Func<StringExactRow, bool>>> Filters =
        new Dictionary<string, Expression<Func<StringExactRow, bool>>>
        {
            ["Code == \"abc\""] = x => x.Code == "abc",
            ["\"ABC\" == Code"] = x => "ABC" == x.Code,
            ["Code != \"abc\""] = x => x.Code != "abc",
            ["!(Code == \"ABC\")"] = x => !(x.Code == "ABC"),
            ["Code == captured café"] = x => x.Code == CapturedCafe,
            ["Code == \"cafe\""] = x => x.Code == "cafe",
            ["{abc}.Contains(Code)"] = x => LowerAbc.Contains(x.Code),
            ["!{abc}.Contains(Code)"] = x => !LowerAbc.Contains(x.Code),
            ["{cafe, CAFÉ}.Contains(Code)"] = x => Cafes.Contains(x.Code),
            ["Code == \"abc\" || Code == \"CAFÉ\""] = x => x.Code == "abc" || x.Code == "CAFÉ",
        };

    public static IEnumerable<object[]> FilterNames() => Filters.Keys.Select(k => new object[] { k });

    [Theory]
    [MemberData(nameof(FilterNames))]
    public async Task Contract_a_string_equality_is_exact_as_in_CSharp(string name)
    {
        if (!Ready()) return;
        var (store, seed) = await Seeded();
        var filter = Filters[name];

        Labels(await store.ReadAsync(filter, null, null, null)).Should().Equal(Labels(seed.Where(filter.Compile())), name);
        (await store.CountAsync(filter)).Should().Be(seed.Count(filter.Compile()), name);
    }

    [Fact]
    public async Task Contract_a_filtered_update_by_a_string_touches_only_the_exact_match()
    {
        if (!Ready()) return;
        var (store, _) = await Seeded();

        await store.UpdateAsync(x => x.Code == "abc", new PropertyUpdate<StringExactRow>().Set(x => x.Hits, 1));
        await Settle();

        Labels(await store.ReadAsync(x => x.Hits == 1, null, null, null)).Should().Equal(new[] { "lower" },
            "a write must never reach a row C# would not match");
    }
}
