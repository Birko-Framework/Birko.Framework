using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Birko.Data.CosmosDB.Views;
using Birko.Data.Stores;
using Birko.Data.Views;
using FluentAssertions;
using Microsoft.Azure.Cosmos;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.CosmosDB.Views.Tests;

/// <summary>
/// TASK-912 (measured): a grouped view ordered by its string group key returns its rows in C#'s Ordinal order, NULL first
/// ascending and last descending, as TASK-909 made the SQL views and every store aggregate do. It was not checked here.
/// </summary>
public sealed class Task912CosmosViewRowOrderLiveTests(ITestOutputHelper output)
{
    public class Row { public string? Code { get; set; } }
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
        .From<Row>().Select<Row, string?>(r => r.Code, v => v.Code).GroupBy<Row, string?>(r => r.Code).Count<Row>(v => v.Cnt).Build();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_grouped_view_is_ordered_by_its_string_key_in_Ordinal_order(bool desc)
    {
        var conn = Environment.GetEnvironmentVariable("BIRKO_COSMOS_CONNECTION");
        if (string.IsNullOrWhiteSpace(conn))
        {
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE"))) throw new InvalidOperationException("no live Cosmos");
            return;
        }
        using var client = new CosmosClient(conn, new CosmosClientOptions { ConnectionMode = ConnectionMode.Gateway });
        var db = (await client.CreateDatabaseIfNotExistsAsync("birko_task912o_" + Guid.NewGuid().ToString("N"))).Database;
        try
        {
            var rows = (await db.CreateContainerIfNotExistsAsync("Rows", "/id")).Container;
            foreach (var code in Codes)
            {
                var id = Guid.NewGuid().ToString();
                await rows.CreateItemAsync(new { id, Code = code }, new PartitionKey(id));
            }
            var order = desc ? OrderBy<ByCode>.ByDescending(v => v.Code) : OrderBy<ByCode>.By(v => v.Code);
            string got;
            try { got = Got((await new CosmosViewStore<ByCode>(rows, Grouped()).QueryAsync(null, order)).Select(r => r.Code)); }
            catch (Exception ex) { got = $"{ex.GetType().Name}: {ex.Message}"; }
            output.WriteLine($"MEASURE | Cosmos DB | {(desc ? "desc" : "asc")} | {got}");
            got.Should().Be(Expected(desc));
        }
        finally
        {
            try { await db.DeleteAsync(); } catch { }
        }
    }
}
