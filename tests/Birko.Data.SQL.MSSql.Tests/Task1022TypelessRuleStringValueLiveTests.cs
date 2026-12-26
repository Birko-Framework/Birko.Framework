using System;
using System.Linq;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.Conditions;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.MSSql.Stores;
using Birko.Rules;
using FluentAssertions;
using Microsoft.Data.SqlClient;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.SQL.MSSql.Tests;

/// <summary>
/// TASK-1022, live SQL Server: a rule whose value is text, on an integer or a Guid column, converted WITHOUT an entity type
/// (<c>RuleConditionConverter.ToConditions(rule)</c>), answers what the compiled rule answers or is refused by name. With no
/// column type the converter takes the text values as string equality and renders the exact text form.
/// </summary>
public class Task1022TypelessRuleStringValueLiveTests(ITestOutputHelper output) : IDisposable
{
    private const string TableName = "T1022MsRows";

    private static string? Host => Environment.GetEnvironmentVariable("BIRKO_MSSQL_HOST");
    private static int Port => int.TryParse(Environment.GetEnvironmentVariable("BIRKO_MSSQL_PORT"), out var p) ? p : 1433;
    private static MSSqlSettings Settings() => new(Host!, LiveDatabase.Dedicated("MSSQL", "task1022typelessrule"),
        Environment.GetEnvironmentVariable("BIRKO_MSSQL_USER") ?? "sa",
        Environment.GetEnvironmentVariable("BIRKO_MSSQL_PASSWORD") ?? "Birko!Passw0rd", Port) { TrustServerCertificate = true };

    [Table(TableName)]
    public class Row : AbstractDatabaseLogModel
    {
        public int Qty { get; set; }
        public Guid Ref { get; set; }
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

    private static readonly Guid Known = Guid.Parse("11111111-2222-3333-4444-555555555555");

    public static TheoryData<string> Rules => new() { "Qty Equal \"5\"", "Qty In [\"5\",\"7\"]", "Ref Equal text", "Ref In [text]" };

    private static Rule Build(string name) => name switch
    {
        "Qty Equal \"5\"" => new Rule("Qty", ComparisonOperator.Equal, "5"),
        "Qty In [\"5\",\"7\"]" => new Rule("Qty", ComparisonOperator.In, new[] { "5", "7" }),
        "Ref Equal text" => new Rule("Ref", ComparisonOperator.Equal, Known.ToString()),
        _ => new Rule("Ref", ComparisonOperator.In, new[] { Known.ToString() }),
    };

    [Theory]
    [MemberData(nameof(Rules))]
    public async Task A_text_value_on_a_non_text_column_answers_as_the_compiled_rule_or_is_refused(string name)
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
        var rows = new[] { new Row { Qty = 5, Ref = Known }, new Row { Qty = 7, Ref = Guid.NewGuid() }, new Row { Qty = 9, Ref = Guid.NewGuid() } };
        foreach (var row in rows) await store.CreateAsync(row);
        var rule = Build(name);
        var evaluator = new RuleEvaluator();
        var expected = rows.Count(r => evaluator.Evaluate(rule, new ObjectRuleContext<Row>(r)).IsMatch);

        long count;
        try
        {
            var conditions = RuleConditionConverter.ToConditions(rule);
            count = await ((AbstractAsyncConnector)store.Connector!).SelectCountAsync(typeof(Row), conditions);
        }
        catch (NotSupportedException)
        {
            return; // refused by name
        }
        output.WriteLine($"{name}: SQL {count}, compiled {expected}");
        count.Should().Be(expected, $"'{name}' through the type-less converter must answer as the compiled rule");
    }
}
