using System;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.MSSql.Stores;
using FluentAssertions;
using Microsoft.Data.SqlClient;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.SQL.MSSql.Tests;

/// <summary>
/// TASK-1018, live SQL Server: a string comparison inside a CASE WHEN test (a conditional in a filter or SET value) is
/// C#'s exact, ordinal equality, as a WHERE equality is since TASK-873. It was a plain <c>=</c>, which follows the column
/// collation, so on SQL Server's default collation <c>"ABC"</c> and <c>"abc "</c> took the branch C# gives only to
/// <c>"abc"</c>.
/// </summary>
public class Task1018CaseWhenStringEqualityLiveTests(ITestOutputHelper output) : IDisposable
{
    private const string TableName = "T1018MsRows";

    private static string? Host => Environment.GetEnvironmentVariable("BIRKO_MSSQL_HOST");
    private static int Port => int.TryParse(Environment.GetEnvironmentVariable("BIRKO_MSSQL_PORT"), out var p) ? p : 1433;
    private static MSSqlSettings Settings() => new(Host!, LiveDatabase.Dedicated("MSSQL", "task1018casewhen"),
        Environment.GetEnvironmentVariable("BIRKO_MSSQL_USER") ?? "sa",
        Environment.GetEnvironmentVariable("BIRKO_MSSQL_PASSWORD") ?? "Birko!Passw0rd", Port) { TrustServerCertificate = true };

    [Table(TableName)]
    public class Row : AbstractDatabaseLogModel
    {
        public string Label { get; set; } = null!;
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
    public async Task A_conditional_on_a_string_test_takes_the_branch_CSharp_takes()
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
        foreach (var label in new[] { "abc", "ABC", "abc " })
            await store.CreateAsync(new Row { Label = label });

        (await store.CountAsync(x => (x.Label == "abc" ? 1 : 0) == 1)).Should().Be(1, "only \"abc\" equals \"abc\" in C#");
        (await store.CountAsync(x => (x.Label != "abc" ? 1 : 0) == 1)).Should().Be(2);
    }
}
