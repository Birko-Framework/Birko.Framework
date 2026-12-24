using System;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.MySQL.Stores;
using FluentAssertions;
using MySqlConnector;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.SQL.MySQL.Tests;

/// <summary>
/// TASK-1018, live MySQL: a string comparison inside a CASE WHEN test (a conditional in a filter or SET value) is
/// C#'s exact, ordinal equality, as a WHERE equality is since TASK-873. It was a plain <c>=</c>, which follows the column
/// collation, so on MySQL's default collation (utf8mb4_0900_ai_ci) <c>"ABC"</c> and <c>"abc "</c> took the branch C# gives only to
/// <c>"abc"</c>.
/// </summary>
public class Task1018CaseWhenStringEqualityLiveTests(ITestOutputHelper output) : IDisposable
{
    private const string TableName = "T1018MyRows";

    private static string? Host => Environment.GetEnvironmentVariable("BIRKO_MYSQL_HOST");
    private static int Port => int.TryParse(Environment.GetEnvironmentVariable("BIRKO_MYSQL_PORT"), out var p) ? p : 3306;
    private static MySqlSettings Settings() => new(Host!, LiveDatabase.Dedicated("MYSQL", "task1018casewhen"),
        Environment.GetEnvironmentVariable("BIRKO_MYSQL_USER") ?? "root",
        Environment.GetEnvironmentVariable("BIRKO_MYSQL_PASSWORD") ?? "root", Port);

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
            using var conn = new MySqlConnection(Settings().GetConnectionString());
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"DROP TABLE IF EXISTS `{TableName}`";
            cmd.ExecuteNonQuery();
        }
        catch { }
    }

    [Fact]
    public async Task A_conditional_on_a_string_test_takes_the_branch_CSharp_takes()
    {
        if (string.IsNullOrWhiteSpace(Host))
        {
            const string message = "SKIPPED: no live MySQL. Set BIRKO_MYSQL_HOST; set BIRKO_REQUIRE_LIVE to make its absence a failure.";
            output.WriteLine(message);
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE"))) throw new InvalidOperationException(message);
            return;
        }
        var store = new AsyncMySQLStore<Row>();
        store.SetSettings(Settings());
        foreach (var label in new[] { "abc", "ABC", "abc " })
            await store.CreateAsync(new Row { Label = label });

        (await store.CountAsync(x => (x.Label == "abc" ? 1 : 0) == 1)).Should().Be(1, "only \"abc\" equals \"abc\" in C#");
        (await store.CountAsync(x => (x.Label != "abc" ? 1 : 0) == 1)).Should().Be(2);
    }
}
