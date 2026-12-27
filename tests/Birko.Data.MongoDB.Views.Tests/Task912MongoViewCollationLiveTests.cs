using System;
using System.Linq;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.MongoDB.Stores;
using Birko.Data.MongoDB.Views;
using Birko.Data.Views;
using FluentAssertions;
using MongoDB.Driver;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.MongoDB.Views.Tests;

/// <summary>
/// TASK-912, live MongoDB: a view over a collection created with a case-insensitive default collation groups and filters as
/// C# does (<see cref="Collation.Simple"/>), on the fly and persistent. Measured before: see the task file.
/// </summary>
public class Task912MongoViewCollationLiveTests(ITestOutputHelper output)
{
    public class T912VRow : AbstractModel { public string? Code { get; set; } }

    public class ByCode
    {
        public string? Code { get; set; }
        public long Cnt { get; set; }
    }

    private static ViewDefinition Grouped(ViewQueryMode mode) => new ViewDefinitionBuilder<ByCode>()
        .HasName("t912_bycode").HasQueryMode(mode)
        .From<T912VRow>()
        .Select<T912VRow, string?>(r => r.Code, v => v.Code)
        .GroupBy<T912VRow, string?>(r => r.Code)
        .Count<T912VRow>(v => v.Cnt)
        .Build();

    [Theory]
    [InlineData(ViewQueryMode.OnTheFly)]
    [InlineData(ViewQueryMode.Persistent)]
    public async Task A_view_over_a_collated_collection_groups_and_filters_as_CSharp(ViewQueryMode mode)
    {
        var host = Environment.GetEnvironmentVariable("BIRKO_MONGO_HOST");
        if (string.IsNullOrWhiteSpace(host))
        {
            const string message = "SKIPPED: no live MongoDB. Set BIRKO_MONGO_HOST; set BIRKO_REQUIRE_LIVE to make its absence a failure.";
            output.WriteLine(message);
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE"))) throw new InvalidOperationException(message);
            return;
        }
        var settings = new Settings(host, "birko_task912_" + Guid.NewGuid().ToString("N"));
        var client = new MongoDBClient(settings);
        try
        {
            await client.Database.CreateCollectionAsync(StorageName.Of(typeof(T912VRow)),
                new CreateCollectionOptions { Collation = new Collation("en", strength: CollationStrength.Secondary) });
            var store = new AsyncMongoDBStore<T912VRow>();
            store.SetSettings(settings);
            foreach (var code in new[] { "zebra", "Zebra", "zebra", "apple" }) await store.CreateAsync(new T912VRow { Code = code });
            if (mode == ViewQueryMode.Persistent) await new MongoViewManager(client).EnsureAsync(Grouped(mode));
            var view = new MongoViewStore<ByCode>(client, Grouped(mode));

            var groups = (await view.QueryAsync()).Select(g => $"{g.Code}:{g.Cnt}").OrderBy(s => s, StringComparer.Ordinal).ToList();
            output.WriteLine($"{mode}: {string.Join(" ", groups)}");
            groups.Should().Equal("Zebra:1", "apple:1", "zebra:2");
            (await view.QueryAsync(v => v.Code == "zebra")).Select(g => g.Cnt).Should().Equal(2L);
        }
        finally
        {
            await client.Database.Client.DropDatabaseAsync(settings.Name);
        }
    }
}
