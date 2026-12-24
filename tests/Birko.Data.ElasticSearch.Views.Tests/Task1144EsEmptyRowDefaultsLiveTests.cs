using System;
using System.Net.Http;
using System.Threading.Tasks;
using Birko.Data.ElasticSearch.Stores;
using Birko.Data.Models;
using Birko.Data.Views;
using FluentAssertions;
using Nest;
using Settings = Birko.Data.ElasticSearch.Stores.Settings;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.ElasticSearch.Views.Tests;

/// <summary>
/// TASK-1144 (the user's decision), live Elasticsearch: the one row an ungrouped aggregate view answers over no documents
/// gives Avg, Min and Max null in a nullable view property and the type's default in a non-nullable one, as every backend
/// does.
/// </summary>
public sealed class Task1144EsEmptyRowDefaultsLiveTests(ITestOutputHelper output) : IDisposable
{
    private static readonly HttpClient Http = new();
    private static string? Url => Environment.GetEnvironmentVariable("BIRKO_ES_URL");
    private readonly string _prefix = "birko1144" + Guid.NewGuid().ToString("N")[..12];

    public class T1144Row : AbstractModel { public int Score { get; set; } }

    public class Totals
    {
        public long Cnt { get; set; }
        public int MinScore { get; set; }
        public int MaxScore { get; set; }
        public double AvgScore { get; set; }
        public int? MinScoreN { get; set; }
        public double? AvgScoreN { get; set; }
    }

    public void Dispose()
    {
        if (string.IsNullOrWhiteSpace(Url)) return;
        try { Http.DeleteAsync(Url!.TrimEnd('/') + "/" + _prefix + "*").GetAwaiter().GetResult(); } catch { }
    }

    [Fact]
    public async Task The_empty_row_is_null_where_nullable_and_the_default_elsewhere()
    {
        if (string.IsNullOrWhiteSpace(Url))
        {
            const string message = "SKIPPED: no live Elasticsearch. Set BIRKO_ES_URL.";
            output.WriteLine(message);
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE"))) throw new InvalidOperationException(message);
            return;
        }
        var settings = new Settings { Location = Url!, Name = _prefix };
        var writer = new AsyncElasticSearchStore<T1144Row>();
        writer.SetSettings(settings);
        var row = new T1144Row { Guid = Guid.NewGuid(), Score = 1 };
        await writer.CreateAsync(row, null, System.Threading.CancellationToken.None);
        await writer.DeleteAsync(row, System.Threading.CancellationToken.None);
        (await Http.PostAsync(Url!.TrimEnd('/') + "/_refresh", null)).EnsureSuccessStatusCode();

        var definition = new ViewDefinitionBuilder<Totals>()
            .From<T1144Row>()
            .Count<T1144Row>(v => v.Cnt)
            .Min<T1144Row, int>(r => r.Score, v => v.MinScore)
            .Max<T1144Row, int>(r => r.Score, v => v.MaxScore)
            .Avg<T1144Row, double>(r => r.Score, v => v.AvgScore)
            .Min<T1144Row, int?>(r => r.Score, v => v.MinScoreN)
            .Avg<T1144Row, double?>(r => r.Score, v => v.AvgScoreN)
            .Build();
        var view = new ElasticSearchViewStore<Totals>(new ElasticClient(new ConnectionSettings(new Uri(Url!))), definition, settings);

        (await view.QueryAsync()).Should().ContainSingle().Which.Should().BeEquivalentTo(new Totals());
    }
}
