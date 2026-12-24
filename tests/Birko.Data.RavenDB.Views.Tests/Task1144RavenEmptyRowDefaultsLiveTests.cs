using System;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.RavenDB.Stores;
using Birko.Data.RavenDB.Views;
using Birko.Data.Views;
using FluentAssertions;
using Raven.Client.Documents.Operations.Indexes;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.RavenDB.Views.Tests;

/// <summary>
/// TASK-1144 (the user's decision), live RavenDB: the one row an ungrouped aggregate view answers over no documents gives
/// Avg, Min and Max null in a nullable view property and the type's default in a non-nullable one, as every backend does.
/// </summary>
public class Task1144RavenEmptyRowDefaultsLiveTests(ITestOutputHelper output)
{
    private static string? Url => Environment.GetEnvironmentVariable("BIRKO_RAVEN_URL");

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

    private static ViewDefinition Whole() => new ViewDefinitionBuilder<Totals>()
        .HasName("T1144Whole").HasQueryMode(ViewQueryMode.Persistent)
        .From<T1144Row>()
        .Count<T1144Row>(v => v.Cnt)
        .Min<T1144Row, int>(r => r.Score, v => v.MinScore)
        .Max<T1144Row, int>(r => r.Score, v => v.MaxScore)
        .Avg<T1144Row, double>(r => r.Score, v => v.AvgScore)
        .Min<T1144Row, int?>(r => r.Score, v => v.MinScoreN)
        .Avg<T1144Row, double?>(r => r.Score, v => v.AvgScoreN)
        .Build();

    [Fact]
    public async Task The_empty_row_is_null_where_nullable_and_the_default_elsewhere()
    {
        if (string.IsNullOrWhiteSpace(Url))
        {
            const string message = "SKIPPED: no live RavenDB. Set BIRKO_RAVEN_URL.";
            output.WriteLine(message);
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE"))) throw new InvalidOperationException(message);
            return;
        }
        using var rows = new AsyncRavenDBStore<T1144Row>(Url!, "birko-task1144-" + Guid.NewGuid().ToString("N"));
        try
        {
            await rows.InitAsync();
            var store = rows.DocumentStore!;
            await new RavenViewManager(store).EnsureAsync(Whole());
            for (var i = 0; i < 100 && (await store.Maintenance.SendAsync(new GetIndexStatisticsOperation("T1144Whole"))).IsStale; i++)
                await Task.Delay(100);

            (await new RavenViewStore<Totals>(store, Whole()).QueryAsync()).Should().ContainSingle().Which.Should().BeEquivalentTo(new Totals());
        }
        finally
        {
            try { await rows.DestroyAsync(); } catch { }
        }
    }
}
