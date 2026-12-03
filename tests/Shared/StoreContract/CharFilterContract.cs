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
/// The row TASK-1025's contract reads: a char, a nullable char, and a counter a filtered update sets. No SQL attribute, so
/// the document stores can link it; a SQL provider's tests register its table (<c>CharFilterContract.TableName</c>).
/// </summary>
public class CharFilterRow : AbstractModel
{
    public string Label { get; set; } = string.Empty;

    public char Letter { get; set; }

    public char? Opt { get; set; }

    public int Hits { get; set; }
}

/// <summary>
/// TASK-1025 — a filter comparing a <see cref="char"/> answers what C# answers, on every backend. C# compiles
/// <c>x.Letter == 'h'</c> as a comparison of both sides widened to <see cref="int"/> (<c>Convert(x.Letter) == 104</c>).
/// <para>
/// Before (measured on all eleven backends, 2026-12-03): the SQL four refused it (a char is no number in a column,
/// TASK-860); Elasticsearch, RavenDB and Cosmos DB compared the stored character with 104 and gave wrong rows with no
/// error (<c>== 'h'</c> matched nothing, <c>!= 'h'</c> every row); and on SQL Server, MySQL and RavenDB a list of chars
/// <c>Contains</c> also matched the other case. MongoDB, InMemory, JSON and XML were right.
/// </para>
/// <para>
/// The user's decisions: an equality matches the exact character, as C# does, even where the database compares text
/// ignoring case; an ordering comparison (<c>&lt;</c>, <c>&gt;</c>) is refused by name on a backend that stores the
/// character as text, because none of them orders text by character code by default.
/// </para>
/// <para>Shared source, linked into each backend's test project, which supplies a fresh, empty store.</para>
/// </summary>
public abstract class CharFilterContract
{
    /// <summary>The table a SQL provider's tests register for <see cref="CharFilterRow"/>.</summary>
    public const string TableName = "T1025CharRows";

    protected virtual bool Ready() => true;

    /// <summary>A fresh, empty store of <see cref="CharFilterRow"/>.</summary>
    protected abstract IAsyncBulkStore<CharFilterRow> NewStore();

    /// <summary>Makes the writes so far visible to a query (Elasticsearch's refresh); nothing elsewhere.</summary>
    protected virtual Task Settle() => Task.CompletedTask;

    /// <summary>
    /// Whether the backend answers an ordering comparison of a char exactly: one that evaluates the C# delegate, or stores
    /// the character as its number (MongoDB). The others refuse it with <see cref="NotSupportedException"/>.
    /// </summary>
    protected abstract bool OrdersChars { get; }

    /// <summary>
    /// Whether the backend compares two fields of a row. Elasticsearch refuses every field-to-field comparison, of any type
    /// (SH-M126): a term query compares a field with a value. There the two-column cases must be refused, never answered.
    /// </summary>
    protected virtual bool ComparesTwoFields => true;

    private static readonly HashSet<string> TwoFieldFilters = new() { "Opt == Letter", "Opt != Letter" };

    // 'h' / 'H' tell an exact match from a case-insensitive one, 'é' / 'e' / 'É' an accent-insensitive one.
    private static List<CharFilterRow> SeedRows() => new()
    {
        new() { Label = "a", Letter = 'a', Opt = 'a' },
        new() { Label = "h", Letter = 'h', Opt = null },
        new() { Label = "H", Letter = 'H', Opt = 'h' },
        new() { Label = "z", Letter = 'z', Opt = 'z' },
        new() { Label = "é", Letter = 'é', Opt = 'e' },
        new() { Label = "e", Letter = 'e', Opt = 'É' },
    };

    private async Task<(IAsyncBulkStore<CharFilterRow> Store, List<CharFilterRow> Seed)> Seeded()
    {
        var store = NewStore();
        var seed = SeedRows();
        foreach (var row in seed) await store.CreateAsync(row);
        await Settle();
        return (store, seed);
    }

    private static List<string> Labels(IEnumerable<CharFilterRow> rows)
        => rows.Select(r => r.Label).OrderBy(l => l, StringComparer.Ordinal).ToList();

    private static readonly char Captured = 'h';
    private static readonly char[] SomeLetters = { 'a', 'z' };
    private static readonly char[] LowerH = { 'h' };
    private static readonly char[] AccentedE = { 'é' };
    private static readonly char?[] OptLowerH = { 'h' };

    private static readonly IReadOnlyDictionary<string, Expression<Func<CharFilterRow, bool>>> Filters =
        new Dictionary<string, Expression<Func<CharFilterRow, bool>>>
        {
            ["Letter == 'h'"] = x => x.Letter == 'h',
            ["'h' == Letter"] = x => 'h' == x.Letter,
            ["Letter == captured"] = x => x.Letter == Captured,
            ["Letter != 'h'"] = x => x.Letter != 'h',
            ["!(Letter == 'h')"] = x => !(x.Letter == 'h'),
            ["Letter == 'é'"] = x => x.Letter == 'é',
            ["Letter == 'h' || Letter == 'z'"] = x => x.Letter == 'h' || x.Letter == 'z',
            ["Opt == 'h'"] = x => x.Opt == 'h',
            ["Opt != 'h'"] = x => x.Opt != 'h',
            ["Opt == null"] = x => x.Opt == null,
            ["Opt != null"] = x => x.Opt != null,
            ["{a, z}.Contains(Letter)"] = x => SomeLetters.Contains(x.Letter),
            ["{h}.Contains(Letter)"] = x => LowerH.Contains(x.Letter),
            ["{é}.Contains(Letter)"] = x => AccentedE.Contains(x.Letter),
            ["!{h}.Contains(Letter)"] = x => !LowerH.Contains(x.Letter),
            ["{h}.Contains(Opt)"] = x => OptLowerH.Contains(x.Opt),
            ["Opt == Letter"] = x => x.Opt == x.Letter,
            ["Opt != Letter"] = x => x.Opt != x.Letter,
        };

    public static IEnumerable<object[]> FilterNames() => Filters.Keys.Select(k => new object[] { k });

    [Theory]
    [MemberData(nameof(FilterNames))]
    public async Task Contract_a_char_equality_matches_what_CSharp_matches(string name)
    {
        if (!Ready()) return;
        var (store, seed) = await Seeded();
        var filter = Filters[name];

        if (!ComparesTwoFields && TwoFieldFilters.Contains(name))
        {
            await FluentActions.Awaiting(() => store.ReadAsync(filter, null, null, null)).Should().ThrowAsync<NotSupportedException>(name);
            return;
        }

        Labels(await store.ReadAsync(filter, null, null, null)).Should().Equal(Labels(seed.Where(filter.Compile())), name);
        (await store.CountAsync(filter)).Should().Be(seed.Count(filter.Compile()), name);
    }

    [Fact]
    public async Task Contract_a_filtered_update_by_char_touches_exactly_the_rows_CSharp_matches()
    {
        if (!Ready()) return;
        var (store, _) = await Seeded();

        await store.UpdateAsync(x => x.Letter == 'h', new PropertyUpdate<CharFilterRow>().Set(x => x.Hits, 1));
        await Settle();

        Labels(await store.ReadAsync(x => x.Hits == 1, null, null, null)).Should().Equal(new[] { "h" },
            "a write must never reach a row C# would not match");
    }

    private static readonly IReadOnlyDictionary<string, Expression<Func<CharFilterRow, bool>>> Orderings =
        new Dictionary<string, Expression<Func<CharFilterRow, bool>>>
        {
            ["Letter < 'b'"] = x => x.Letter < 'b',
            ["Letter <= 'H'"] = x => x.Letter <= 'H',
            ["Letter > 'Z'"] = x => x.Letter > 'Z',
            ["Letter >= 'e'"] = x => x.Letter >= 'e',
            ["Opt < 'b'"] = x => x.Opt < 'b',
            // Non-null rows only: MongoDB ranks a null below every value, so a two-column ordering over a null row is a
            // separate defect of its own (not a char one), filed apart.
            ["Opt != null && Letter > Opt"] = x => x.Opt != null && x.Letter > x.Opt,
        };

    public static IEnumerable<object[]> OrderingNames() => Orderings.Keys.Select(k => new object[] { k });

    [Theory]
    [MemberData(nameof(OrderingNames))]
    public async Task Contract_a_char_ordering_is_exact_or_refused_by_name(string name)
    {
        if (!Ready()) return;
        var (store, seed) = await Seeded();
        var filter = Orderings[name];

        if (OrdersChars)
        {
            Labels(await store.ReadAsync(filter, null, null, null)).Should().Equal(Labels(seed.Where(filter.Compile())), name);
            return;
        }

        // The reason may sit in an inner exception: Elasticsearch wraps a translation error in its own, which adds the filter.
        var refusal = (await FluentActions.Awaiting(() => store.ReadAsync(filter, null, null, null)).Should()
            .ThrowAsync<NotSupportedException>(name)).Which;
        var reasons = new List<string>();
        for (Exception? e = refusal; e != null; e = e.InnerException) reasons.Add(e.Message);
        reasons.Should().Contain(m => m.Contains("char"), $"{name} is refused naming the char");
    }
}
