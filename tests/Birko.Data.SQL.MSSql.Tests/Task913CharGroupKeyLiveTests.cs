using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.MSSql.Stores;
using Birko.Data.Stores;
using FluentAssertions;
using Microsoft.Data.SqlClient;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.SQL.MSSql.Tests;

/// <summary>
/// TASK-913, live SQL Server: an aggregate grouped by a <c>char</c> column makes the groups C# makes (<c>'a'</c> and
/// <c>'A'</c> apart) and orders them ordinally, as TASK-911 / TASK-909 made a <c>string</c> key do. Only <c>string</c> was
/// covered, so a <c>char</c> key followed the collation and merged <c>'a'</c> with <c>'A'</c>.
/// </summary>
public class Task913CharGroupKeyLiveTests(ITestOutputHelper output) : IDisposable
{
    private const string TableName = "T913MsRows";

    private static string? Host => Environment.GetEnvironmentVariable("BIRKO_MSSQL_HOST");
    private static int Port => int.TryParse(Environment.GetEnvironmentVariable("BIRKO_MSSQL_PORT"), out var p) ? p : 1433;
    private static MSSqlSettings Settings() => new(Host!, LiveDatabase.Dedicated("MSSQL", "task913chargroup"),
        Environment.GetEnvironmentVariable("BIRKO_MSSQL_USER") ?? "sa",
        Environment.GetEnvironmentVariable("BIRKO_MSSQL_PASSWORD") ?? "Birko!Passw0rd", Port) { TrustServerCertificate = true };

    [Table(TableName)]
    public class Row : AbstractDatabaseLogModel
    {
        public char Letter { get; set; }
        public int Amount { get; set; }
    }

    public void Dispose()
    {
        if (string.IsNullOrWhiteSpace(Host)) return;
        try
        {
            using var conn = new SqlConnection(Settings().GetConnectionString());
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"DROP TABLE IF EXISTS [{TableName}]";
            cmd.ExecuteNonQuery();
        }
        catch { }
    }

    [Fact]
    public async Task A_char_group_key_groups_and_orders_as_CSharp()
    {
        if (string.IsNullOrWhiteSpace(Host))
        {
            const string message = "SKIPPED: no live SQL Server. Set BIRKO_MSSQL_HOST; set BIRKO_REQUIRE_LIVE to make its absence a failure.";
            output.WriteLine(message);
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE"))) throw new InvalidOperationException(message);
            return;
        }
        var store = new AsyncMSSqlStore<Row>();
        store.SetSettings(Settings());
        var rows = new[] { new Row { Letter = 'a', Amount = 1 }, new Row { Letter = 'A', Amount = 2 }, new Row { Letter = 'a', Amount = 4 } };
        foreach (var row in rows) await store.CreateAsync(row);
        var query = new AggregateQuery<Row>
        {
            GroupByFields = new[] { "Letter" },
            Aggregates = new[] { new AggregateField(AggregateFunction.Sum, "Amount", "total") },
            OrderBy = new Dictionary<string, bool> { ["Letter"] = false },
        };

        var server = (await store.AggregateAsync(query)).Select(r => (Convert.ToChar(r.Values["Letter"]), Convert.ToInt64(r.Values["total"]))).ToList();
        var memory = AggregateHelper.LinqAggregate(rows, query).Select(r => (Convert.ToChar(r.Values["Letter"]), Convert.ToInt64(r.Values["total"]))).ToList();

        output.WriteLine("server: " + string.Join(", ", server) + " | memory: " + string.Join(", ", memory));
        server.Should().Equal(memory, "'A' (65) and 'a' (97) are two groups, ordered ordinally");
    }
}
