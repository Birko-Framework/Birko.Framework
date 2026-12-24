using System;
using System.Threading.Tasks;
using Birko.Data.Views;
using FluentAssertions;
using Microsoft.Azure.Cosmos;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.CosmosDB.Views.Tests;

/// <summary>
/// TASK-1144 (the user's decision), live against the Cosmos emulator: the one row an ungrouped aggregate view answers over
/// no rows gives Avg, Min and Max null in a nullable view property and the type's default in a non-nullable one, as every
/// backend does.
/// </summary>
public sealed class Task1144CosmosEmptyRowDefaultsTests(ITestOutputHelper output) : IAsyncLifetime
{
    private CosmosClient? _client;
    private Database? _db;
    private Container? _rows;

    public class Row { public string? id { get; set; } public int Score { get; set; } }

    public class Totals
    {
        public long Cnt { get; set; }
        public int MinScore { get; set; }
        public int MaxScore { get; set; }
        public double AvgScore { get; set; }
        public int? MinScoreN { get; set; }
        public double? AvgScoreN { get; set; }
    }

    public async Task InitializeAsync()
    {
        var conn = Environment.GetEnvironmentVariable("BIRKO_COSMOS_CONNECTION");
        if (string.IsNullOrWhiteSpace(conn))
        {
            output.WriteLine("SKIPPED: no live Cosmos. Set BIRKO_COSMOS_CONNECTION.");
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE")))
                throw new InvalidOperationException("BIRKO_REQUIRE_LIVE is set but BIRKO_COSMOS_CONNECTION is not.");
            return;
        }
        _client = new CosmosClient(conn, new CosmosClientOptions { ConnectionMode = ConnectionMode.Gateway });
        _db = (await _client.CreateDatabaseIfNotExistsAsync("birko_task1144v_" + Guid.NewGuid().ToString("N"))).Database;
        _rows = (await _db.CreateContainerIfNotExistsAsync("Rows", "/id")).Container;
    }

    public async Task DisposeAsync()
    {
        if (_db != null) { try { await _db.DeleteAsync(); } catch { /* best-effort */ } }
        _client?.Dispose();
    }

    [Fact]
    public async Task The_empty_row_is_null_where_nullable_and_the_default_elsewhere()
    {
        if (_rows == null) return;
        var view = new ViewDefinitionBuilder<Totals>()
            .From<Row>()
            .Count<Row>(v => v.Cnt)
            .Min<Row, int>(r => r.Score, v => v.MinScore)
            .Max<Row, int>(r => r.Score, v => v.MaxScore)
            .Avg<Row, double>(r => r.Score, v => v.AvgScore)
            .Min<Row, int?>(r => r.Score, v => v.MinScoreN)
            .Avg<Row, double?>(r => r.Score, v => v.AvgScoreN)
            .Build();

        (await new CosmosViewStore<Totals>(_rows, view).QueryAsync()).Should().ContainSingle().Which.Should().BeEquivalentTo(new Totals());
    }
}
