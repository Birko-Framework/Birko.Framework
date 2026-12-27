using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.RavenDB.Stores;
using Birko.Data.RavenDB.Views;
using Birko.Data.Stores;
using Birko.Data.Views;
using FluentAssertions;
using Raven.Client.Documents.Operations.Indexes;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.RavenDB.Views.Tests;

/// <summary>
/// TASK-912 (measured): a grouped view ordered by its string group key returns its rows in C#'s Ordinal order, NULL first
/// ascending and last descending, as TASK-909 made the SQL views and every store aggregate do. It was not checked here.
/// </summary>
public class Task912RavenViewRowOrderLiveTests(ITestOutputHelper output)
{
    private static string? Url => Environment.GetEnvironmentVariable("BIRKO_RAVEN_URL");
    public class T912ORow : AbstractModel { public string? Code { get; set; } }
    public class ByCode { public string? Code { get; set; } public long Cnt { get; set; } }

    internal static readonly string?[] Codes = { "apple", "Banana", "\u00e9clair", "Zebra", "a", null };

    internal static string Expected(bool desc)
    {
        var sorted = Codes.OrderBy(c => c, Comparer<string?>.Create((x, y) => x == null ? (y == null ? 0 : -1) : y == null ? 1 : string.CompareOrdinal(x, y))).ToList();
        if (desc) sorted.Reverse();
        return string.Join(" ", sorted.Select(c => c ?? "null"));
    }

    internal static string Got(IEnumerable<string?> codes) => string.Join(" ", codes.Select(c => c ?? "null"));

    private static ViewDefinition Grouped() => new ViewDefinitionBuilder<ByCode>()
        .HasName("T912Order").HasQueryMode(ViewQueryMode.Persistent).From<T912ORow>()
        .Select<T912ORow, string?>(r => r.Code, v => v.Code).GroupBy<T912ORow, string?>(r => r.Code).Count<T912ORow>(v => v.Cnt).Build();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_grouped_view_is_ordered_by_its_string_key_in_Ordinal_order(bool desc)
    {
        if (string.IsNullOrWhiteSpace(Url))
        {
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE"))) throw new InvalidOperationException("no live RavenDB");
            return;
        }
        using var rows = new AsyncRavenDBStore<T912ORow>(Url!, "birko-task912o-" + Guid.NewGuid().ToString("N"));
        try
        {
            await rows.InitAsync();
            foreach (var code in Codes) await rows.CreateAsync(new T912ORow { Code = code });
            var store = rows.DocumentStore!;
            await new RavenViewManager(store).EnsureAsync(Grouped());
            for (var i = 0; i < 100 && (await store.Maintenance.SendAsync(new GetIndexStatisticsOperation("T912Order"))).IsStale; i++)
                await Task.Delay(100);
            var order = desc ? OrderBy<ByCode>.ByDescending(v => v.Code) : OrderBy<ByCode>.By(v => v.Code);
            string got;
            try { got = Got((await new RavenViewStore<ByCode>(store, Grouped()).QueryAsync(null, order)).Select(r => r.Code)); }
            catch (Exception ex) { got = $"{ex.GetType().Name}: {ex.Message}"; }
            output.WriteLine($"MEASURE | RavenDB | {(desc ? "desc" : "asc")} | {got}");
            got.Should().Be(Expected(desc));
        }
        finally
        {
            try { await rows.DestroyAsync(); } catch { }
        }
    }
}
