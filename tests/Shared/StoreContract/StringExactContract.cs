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

    // ---------------------------------------------------------------- TASK-1159: string methods with a comparison

    /// <summary>
    /// TASK-1159: a measured gap: this store has no exact form for a string method with <paramref name="comparison"/> and
    /// refuses it by name; the reason, or null.
    /// </summary>
    protected virtual string? RefusesStringMethod(string method, StringComparison comparison) => null;

    private static readonly IReadOnlyDictionary<string, (StringComparison Comparison, Expression<Func<StringExactRow, bool>> Filter)> MethodFilters =
        new Dictionary<string, (StringComparison, Expression<Func<StringExactRow, bool>>)>
        {
            ["StartsWith(\"ab\", Ordinal)"] = (StringComparison.Ordinal, x => x.Code.StartsWith("ab", StringComparison.Ordinal)),
            ["StartsWith(\"ab\", OrdinalIgnoreCase)"] = (StringComparison.OrdinalIgnoreCase, x => x.Code.StartsWith("ab", StringComparison.OrdinalIgnoreCase)),
            ["Contains(\"BC\", Ordinal)"] = (StringComparison.Ordinal, x => x.Code.Contains("BC", StringComparison.Ordinal)),
            ["Contains(\"BC\", OrdinalIgnoreCase)"] = (StringComparison.OrdinalIgnoreCase, x => x.Code.Contains("BC", StringComparison.OrdinalIgnoreCase)),
            ["EndsWith(\"FÉ\", Ordinal)"] = (StringComparison.Ordinal, x => x.Code.EndsWith("FÉ", StringComparison.Ordinal)),
            ["EndsWith(\"FÉ\", OrdinalIgnoreCase)"] = (StringComparison.OrdinalIgnoreCase, x => x.Code.EndsWith("FÉ", StringComparison.OrdinalIgnoreCase)),
            ["Equals(Code, \"abc\", OrdinalIgnoreCase)"] = (StringComparison.OrdinalIgnoreCase, x => string.Equals(x.Code, "abc", StringComparison.OrdinalIgnoreCase)),
            ["Equals(Code, \"café\", OrdinalIgnoreCase)"] = (StringComparison.OrdinalIgnoreCase, x => string.Equals(x.Code, "café", StringComparison.OrdinalIgnoreCase)),
            ["StartsWith(\"CAF\u00c9\", OrdinalIgnoreCase)"] = (StringComparison.OrdinalIgnoreCase, x => x.Code.StartsWith("CAFÉ", StringComparison.OrdinalIgnoreCase)),
            ["!StartsWith(\"ab\", OrdinalIgnoreCase)"] = (StringComparison.OrdinalIgnoreCase, x => !x.Code.StartsWith("ab", StringComparison.OrdinalIgnoreCase)),
        };

    public static IEnumerable<object[]> MethodFilterNames() => MethodFilters.Keys.Select(k => new object[] { k });

    /// <summary>
    /// TASK-1159 (measured): a string method with an explicit <see cref="StringComparison.Ordinal"/> or
    /// <see cref="StringComparison.OrdinalIgnoreCase"/> reads what C# selects, or is refused by name where the store declares
    /// it (<see cref="RefusesStringMethod"/>); never a different answer. Elasticsearch and RavenDB answered
    /// <c>OrdinalIgnoreCase</c> case-sensitively (found by TASK-915).
    /// </summary>
    [Theory]
    [MemberData(nameof(MethodFilterNames))]
    public async Task Contract_a_string_method_with_a_comparison_reads_what_CSharp_selects(string name)
    {
        if (!Ready()) return;
        var (store, seed) = await Seeded();
        var (comparison, filter) = MethodFilters[name];
        Func<Task<List<string>>> read = async () => Labels(await store.ReadAsync(filter, null, null, null));

        var method = name.TrimStart('!').Split('(')[0];
        if (RefusesStringMethod(method, comparison) is { } reason)
        {
            // Inverted (rule 56): refused by name (a NotSupportedException, or the provider's query exception naming the method).
            (await read.Should().ThrowAsync<Exception>(reason)).Which.Should().Match<Exception>(e => e is NotSupportedException || e.Message.Contains(method));
            return;
        }
        (await read()).Should().Equal(Labels(seed.Where(filter.Compile())), name);
    }
}
