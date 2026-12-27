using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.MongoDB.Stores;
using Birko.Data.MongoDB.Views;
using Birko.Data.Stores;
using Birko.Data.Views;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.MongoDB.Views.Tests;

/// <summary>
/// TASK-912 (measured): a grouped view ordered by its string group key returns its rows in C#'s Ordinal order, NULL first
/// ascending and last descending, as TASK-909 made the SQL views and every store aggregate do. It was not checked here.
/// </summary>
public class Task912MongoViewRowOrderLiveTests(ITestOutputHelper output)
{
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

    private static ViewDefinition Grouped(ViewQueryMode mode) => new ViewDefinitionBuilder<ByCode>()
        .HasName("t912_order").HasQueryMode(mode).From<T912ORow>()
        .Select<T912ORow, string?>(r => r.Code, v => v.Code).GroupBy<T912ORow, string?>(r => r.Code).Count<T912ORow>(v => v.Cnt).Build();

    [Theory]
    [InlineData(ViewQueryMode.OnTheFly, false)]
    [InlineData(ViewQueryMode.OnTheFly, true)]
    [InlineData(ViewQueryMode.Persistent, false)]
    [InlineData(ViewQueryMode.Persistent, true)]
    public async Task A_grouped_view_is_ordered_by_its_string_key_in_Ordinal_order(ViewQueryMode mode, bool desc)
    {
        var host = Environment.GetEnvironmentVariable("BIRKO_MONGO_HOST");
        if (string.IsNullOrWhiteSpace(host))
        {
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE"))) throw new InvalidOperationException("no live MongoDB");
            return;
        }
        var settings = new Settings(host, "birko_task912o_" + Guid.NewGuid().ToString("N"));
        var client = new MongoDBClient(settings);
        try
        {
            var store = new AsyncMongoDBStore<T912ORow>();
            store.SetSettings(settings);
            foreach (var code in Codes) await store.CreateAsync(new T912ORow { Code = code });
            if (mode == ViewQueryMode.Persistent) await new MongoViewManager(client).EnsureAsync(Grouped(mode));
            var order = desc ? OrderBy<ByCode>.ByDescending(v => v.Code) : OrderBy<ByCode>.By(v => v.Code);
            var got = Got((await new MongoViewStore<ByCode>(client, Grouped(mode)).QueryAsync(null, order)).Select(r => r.Code));
            output.WriteLine($"MEASURE | MongoDB | {mode} | {(desc ? "desc" : "asc")} | {got}");
            got.Should().Be(Expected(desc));
        }
        finally
        {
            await client.Database.Client.DropDatabaseAsync(settings.Name);
        }
    }
}
