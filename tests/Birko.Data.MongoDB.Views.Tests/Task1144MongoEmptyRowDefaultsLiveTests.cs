using System;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.MongoDB.Stores;
using Birko.Data.MongoDB.Views;
using Birko.Data.Views;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.MongoDB.Views.Tests;

/// <summary>
/// TASK-1144 (the user's decision), live MongoDB: the one row an ungrouped aggregate view answers over no documents
/// (TASK-886) gives Avg, Min and Max null in a nullable view property and the type's default in a non-nullable one, as
/// every backend does. MongoDB wrote BSON null into both, which a non-nullable property cannot take.
/// </summary>
public class Task1144MongoEmptyRowDefaultsLiveTests(ITestOutputHelper output)
{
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

    private static ViewDefinition Whole(ViewQueryMode mode) => new ViewDefinitionBuilder<Totals>()
        .HasName("t1144_whole").HasQueryMode(mode)
        .From<T1144Row>()
        .Count<T1144Row>(v => v.Cnt)
        .Min<T1144Row, int>(r => r.Score, v => v.MinScore)
        .Max<T1144Row, int>(r => r.Score, v => v.MaxScore)
        .Avg<T1144Row, double>(r => r.Score, v => v.AvgScore)
        .Min<T1144Row, int?>(r => r.Score, v => v.MinScoreN)
        .Avg<T1144Row, double?>(r => r.Score, v => v.AvgScoreN)
        .Build();

    [Theory]
    [InlineData(ViewQueryMode.OnTheFly)]
    [InlineData(ViewQueryMode.Persistent)]
    public async Task The_empty_row_is_null_where_nullable_and_the_default_elsewhere(ViewQueryMode mode)
    {
        var host = Environment.GetEnvironmentVariable("BIRKO_MONGO_HOST");
        if (string.IsNullOrWhiteSpace(host))
        {
            const string message = "SKIPPED: no live MongoDB. Set BIRKO_MONGO_HOST; set BIRKO_REQUIRE_LIVE to make its absence a failure.";
            output.WriteLine(message);
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE"))) throw new InvalidOperationException(message);
            return;
        }
        var settings = new Settings(host, "birko_task1144_" + Guid.NewGuid().ToString("N"));
        var client = new MongoDBClient(settings);
        try
        {
            var store = new AsyncMongoDBStore<T1144Row>();
            store.SetSettings(settings);
            await store.CreateAsync(new T1144Row { Score = 1 });
            await store.DeleteAsync(r => r.Score == 1);
            if (mode == ViewQueryMode.Persistent) await new MongoViewManager(client).EnsureAsync(Whole(mode));
            var view = new MongoViewStore<Totals>(client, Whole(mode));

            (await view.QueryAsync()).Should().ContainSingle().Which.Should().BeEquivalentTo(new Totals());
            (await view.QueryFirstAsync()).Should().BeEquivalentTo(new Totals());
        }
        finally
        {
            await client.Database.Client.DropDatabaseAsync(settings.Name);
        }
    }
}
