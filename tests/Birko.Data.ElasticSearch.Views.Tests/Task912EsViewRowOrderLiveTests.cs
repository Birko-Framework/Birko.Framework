using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Birko.Data.ElasticSearch.Stores;
using Birko.Data.Models;
using Birko.Data.Stores;
using Birko.Data.Views;
using FluentAssertions;
using Nest;
using Settings = Birko.Data.ElasticSearch.Stores.Settings;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.ElasticSearch.Views.Tests;

/// <summary>
/// TASK-912 (measured): a grouped view ordered by its string group key returns its rows in C#'s Ordinal order, NULL first
/// ascending and last descending, as TASK-909 made the SQL views and every store aggregate do. It was not checked here.
/// </summary>
public sealed class Task912EsViewRowOrderLiveTests(ITestOutputHelper output) : IDisposable
{
    private static readonly HttpClient Http = new();
    private static string? Url => Environment.GetEnvironmentVariable("BIRKO_ES_URL");
    private readonly string _prefix = "birko912o" + Guid.NewGuid().ToString("N")[..12];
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

    public void Dispose()
    {
        if (string.IsNullOrWhiteSpace(Url)) return;
        try { Http.DeleteAsync(Url!.TrimEnd('/') + "/" + _prefix + "*").GetAwaiter().GetResult(); } catch { }
    }

    private static ViewDefinition Grouped() => new ViewDefinitionBuilder<ByCode>()
        .From<T912ORow>().Select<T912ORow, string?>(r => r.Code, v => v.Code).GroupBy<T912ORow, string?>(r => r.Code).Count<T912ORow>(v => v.Cnt).Build();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_grouped_view_is_ordered_by_its_string_key_in_Ordinal_order(bool desc)
    {
        if (string.IsNullOrWhiteSpace(Url))
        {
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE"))) throw new InvalidOperationException("no live Elasticsearch");
            return;
        }
        var settings = new Settings { Location = Url!, Name = _prefix };
        var store = new AsyncElasticSearchStore<T912ORow>();
        store.SetSettings(settings);
        foreach (var code in Codes) await store.CreateAsync(new T912ORow { Code = code }, null, CancellationToken.None);
        (await Http.PostAsync(Url!.TrimEnd('/') + "/_refresh", null)).EnsureSuccessStatusCode();
        var order = desc ? OrderBy<ByCode>.ByDescending(v => v.Code) : OrderBy<ByCode>.By(v => v.Code);
        string got;
        try { got = Got((await new ElasticSearchViewStore<ByCode>(new ElasticClient(new ConnectionSettings(new Uri(Url!))), Grouped(), settings).QueryAsync(null, order)).Select(r => r.Code)); }
        catch (Exception ex) { got = $"{ex.GetType().Name}: {ex.Message}"; }
        output.WriteLine($"MEASURE | Elasticsearch | {(desc ? "desc" : "asc")} | {got}");
        got.Should().Be(Expected(desc));
    }
}
