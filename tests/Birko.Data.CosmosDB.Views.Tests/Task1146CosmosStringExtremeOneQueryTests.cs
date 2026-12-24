using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Birko.Data.CosmosDB.Serialization;
using Birko.Data.Views;
using FluentAssertions;
using Microsoft.Azure.Cosmos;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.CosmosDB.Views.Tests;

/// <summary>
/// TASK-1146, live against the Cosmos emulator: a view with a string MIN/MAX runs its statement once, the check columns
/// read from the same response. It ran the whole grouping statement twice (measured: two query requests per read). Run
/// with the SDK's default serializer and with Birko's own (<see cref="CosmosGuidIdSerializer"/>), since the rows are read
/// through the client's serializer.
/// </summary>
public sealed class Task1146CosmosStringExtremeOneQueryTests(ITestOutputHelper output) : IAsyncLifetime
{
    private sealed class QueryCounter : RequestHandler
    {
        public int Queries;

        public override Task<ResponseMessage> SendAsync(RequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Headers["x-ms-documentdb-isquery"] == "True" || request.Headers["x-ms-documentdb-query"] != null
                || request.Headers.ContentType?.Contains("query+json") == true)
                Interlocked.Increment(ref Queries);
            return base.SendAsync(request, cancellationToken);
        }
    }

    public class Row
    {
        public string? id { get; set; }
        public string? Grp { get; set; }
        public string? S { get; set; }
    }

    public class Text
    {
        public string? Grp { get; set; }
        public string? Low { get; set; }
        public string? High { get; set; }
    }

    private string? _conn;
    private readonly string _dbName = "birko_task1146v_" + Guid.NewGuid().ToString("N");

    public Task InitializeAsync()
    {
        _conn = Environment.GetEnvironmentVariable("BIRKO_COSMOS_CONNECTION");
        if (!string.IsNullOrWhiteSpace(_conn)) return Task.CompletedTask;
        output.WriteLine("SKIPPED: no live Cosmos. Set BIRKO_COSMOS_CONNECTION.");
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE")))
            throw new InvalidOperationException("BIRKO_REQUIRE_LIVE is set but BIRKO_COSMOS_CONNECTION is not.");
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        if (string.IsNullOrWhiteSpace(_conn)) return;
        using var client = new CosmosClient(_conn, new CosmosClientOptions { ConnectionMode = ConnectionMode.Gateway });
        try { await client.GetDatabase(_dbName).DeleteAsync(); } catch { /* best-effort */ }
    }

    private static ViewDefinition View() => new ViewDefinitionBuilder<Text>()
        .From<Row>()
        .GroupBy<Row, string?>(r => r.Grp)
        .Select<Row, string?>(r => r.Grp, v => v.Grp)
        .Min<Row, string?>(r => r.S, v => v.Low)
        .Max<Row, string?>(r => r.S, v => v.High)
        .Build();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_string_extreme_view_runs_one_query_and_still_answers_and_refuses(bool birkoSerializer)
    {
        if (string.IsNullOrWhiteSpace(_conn)) return;
        var counter = new QueryCounter();
        var options = new CosmosClientOptions { ConnectionMode = ConnectionMode.Gateway };
        options.CustomHandlers.Add(counter);
        if (birkoSerializer) options.Serializer = new CosmosGuidIdSerializer();
        using var client = new CosmosClient(_conn, options);
        var db = (await client.CreateDatabaseIfNotExistsAsync(_dbName)).Database;
        var rows = (await db.CreateContainerIfNotExistsAsync("Rows" + (birkoSerializer ? "B" : "D"), "/id")).Container;
        foreach (var (grp, s) in new[] { ("plain", "Banana"), ("plain", "apple"), ("mixed", "\U0001F600"), ("mixed", "～") })
        {
            var row = new Row { id = Guid.NewGuid().ToString(), Grp = grp, S = s };
            await rows.CreateItemAsync(row, new PartitionKey(row.id));
        }
        var store = new CosmosViewStore<Text>(rows, View());

        counter.Queries = 0;
        var plain = (await store.QueryAsync(v => v.Grp == "plain")).Single();
        output.WriteLine($"query requests: {counter.Queries}");
        (plain.Low, plain.High).Should().Be(("Banana", "apple"));
        counter.Queries.Should().Be(1, "the check columns come from the same response");

        await store.Invoking(s => s.QueryAsync(v => v.Grp == "mixed")).Should().ThrowAsync<NotSupportedException>();
    }
}
