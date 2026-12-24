using System;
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
/// TASK-1145 (one of TASK-912's unchecked view row orders), live: a grouped Elasticsearch view orders its rows by a string
/// key ordinally, as TASK-909 made the store aggregates, SQL views and the Cosmos DB grouped view do. It sorted them in
/// memory with the default comparer, the process culture, so <c>"apple"</c> came before <c>"Banana"</c>.
/// <para>Gated on <c>BIRKO_ES_URL</c>; set <c>BIRKO_REQUIRE_LIVE</c> to make its absence a failure.</para>
/// </summary>
public sealed class Task1145EsGroupedViewOrdinalOrderLiveTests(ITestOutputHelper output) : IDisposable
{
    private static readonly HttpClient Http = new();
    private static string? Url => Environment.GetEnvironmentVariable("BIRKO_ES_URL");
    private readonly string _prefix = "birko1145" + Guid.NewGuid().ToString("N")[..12];

    public class T1145Order : AbstractModel
    {
        public string? Code { get; set; }
        public int Qty { get; set; }
    }

    public class CodeTotalView
    {
        public string? Code { get; set; }
        public long N { get; set; }
    }

    private bool Ready()
    {
        if (!string.IsNullOrWhiteSpace(Url)) return true;
        const string message = "SKIPPED: no live Elasticsearch. Set BIRKO_ES_URL; set BIRKO_REQUIRE_LIVE to make its absence a failure.";
        output.WriteLine(message);
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE")))
            throw new InvalidOperationException(message);
        return false;
    }

    public void Dispose()
    {
        if (string.IsNullOrWhiteSpace(Url)) return;
        try { Http.DeleteAsync(Url!.TrimEnd('/') + "/" + _prefix + "*").GetAwaiter().GetResult(); } catch { }
    }

    [Fact]
    public async Task A_grouped_view_orders_its_rows_by_a_string_key_ordinally()
    {
        if (!Ready()) return;
        var settings = new Settings { Location = Url!, Name = _prefix };
        var writer = new AsyncElasticSearchStore<T1145Order>();
        writer.SetSettings(settings);
        foreach (var code in new[] { "apple", "Banana", "cherry", "apple" })
            await writer.CreateAsync(new T1145Order { Guid = Guid.NewGuid(), Code = code, Qty = 1 }, null, CancellationToken.None);
        (await Http.PostAsync(Url!.TrimEnd('/') + "/_refresh", null)).EnsureSuccessStatusCode();

        var definition = new ViewDefinitionBuilder<CodeTotalView>()
            .From<T1145Order>()
            .GroupBy<T1145Order, string?>(o => o.Code)
            .Select<T1145Order, string?>(o => o.Code, v => v.Code)
            .Count<T1145Order>(v => v.N)
            .Build();
        var view = new ElasticSearchViewStore<CodeTotalView>(new ElasticClient(new ConnectionSettings(new Uri(Url!))), definition, settings);

        (await view.QueryAsync(null, OrderBy<CodeTotalView>.By(v => v.Code))).Select(v => v.Code)
            .Should().Equal(new[] { "Banana", "apple", "cherry" }, "ordinal: 'B' (66) sorts before 'a' (97)");
        (await view.QueryAsync(null, OrderBy<CodeTotalView>.ByDescending(v => v.Code))).Select(v => v.Code)
            .Should().Equal("cherry", "apple", "Banana");
    }
}
