using System; using System.Collections.Generic; using System.Linq; using System.Threading.Tasks;
using Birko.Data.Models; using Birko.Data.SQL.Attributes; using Birko.Data.SQL.Connectors; using Birko.Data.SQL.PostgreSQL.Stores;
using FluentAssertions; using Npgsql; using Xunit; using Xunit.Abstractions;
namespace Birko.Data.SQL.PostgreSQL.Tests;
/// <summary>TASK-183: SH-L255, L264, and SH-L252 against a live server.</summary>
public class Task183PostgreSqlSettingsTests
{
    private readonly ITestOutputHelper _output;
    public Task183PostgreSqlSettingsTests(ITestOutputHelper output) => _output = output;

    [Fact] public void A_parameterless_instance_has_the_default_port() => new PostgreSqlSettings().Port.Should().Be(5432);
    [Fact] public void Empty_credentials_are_left_out()
        => new PostgreSqlSettings("h", "db", "", "").GetConnectionString().Should().NotContain("Username").And.NotContain("Password");

    private static string? Host => Environment.GetEnvironmentVariable("BIRKO_PG_HOST");
    private static int Port => int.TryParse(Environment.GetEnvironmentVariable("BIRKO_PG_PORT"), out var p) ? p : 5432;
    private static string User => Environment.GetEnvironmentVariable("BIRKO_PG_USER") ?? "postgres";
    private static string Password => Environment.GetEnvironmentVariable("BIRKO_PG_PASSWORD") ?? "postgres";
    private static string Database => LiveDatabase.Dedicated("PG", "task183copy");

    private bool RequireServer()
    {
        if (!string.IsNullOrWhiteSpace(Host)) return true;
        const string message = "SKIPPED: no live PostgreSQL. Set BIRKO_PG_HOST to exercise this test; set BIRKO_REQUIRE_LIVE to make its absence a failure.";
        _output.WriteLine(message);
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE"))) throw new InvalidOperationException(message);
        return false;
    }

    [Table("PgTask183")]
    public class Row : AbstractModel { public string? Name { get; set; } }

    private List<string> BulkInsertStatements(bool useBinaryImport, bool async)
    {
        var settings = new PostgreSqlSettings(Host!, Database, User, Password) { Port = Port, UseBinaryImport = useBinaryImport,
            Schema = useBinaryImport ? null : "public" }; // two values, two ids (SH-L250 refuses one id with two values)
        using (var connection = new NpgsqlConnection(settings.GetConnectionString()))
        {
            connection.Open();
            using var drop = connection.CreateCommand();
            drop.CommandText = "DROP TABLE IF EXISTS \"PgTask183\"";
            drop.ExecuteNonQuery();
        }
        var connector = (PostgreSQLConnector)DataBase.GetConnector<PostgreSQLConnector>(settings);
        connector.CreateTable(new[] { typeof(Row) });
        var statements = new List<string>();
        OnExecute record = s => statements.Add(s);
        connector.OnExecute += record;
        try
        {
            var rows = new object[] { new Row { Guid = Guid.NewGuid(), Name = "a" }, new Row { Guid = Guid.NewGuid(), Name = "b" } };
            if (async) connector.BulkInsertAsync(typeof(Row), rows).GetAwaiter().GetResult();
            else connector.BulkInsert(typeof(Row), rows);
        }
        finally { connector.OnExecute -= record; }
        return statements;
    }

    [Theory, InlineData(false), InlineData(true)] // SH-L252
    public void UseBinaryImport_false_inserts_without_COPY(bool async)
    {
        if (!RequireServer()) return;
        var statements = BulkInsertStatements(useBinaryImport: false, async);
        statements.Should().NotContain(s => s.TrimStart().StartsWith("COPY", StringComparison.OrdinalIgnoreCase));
        statements.Should().Contain(s => s.Contains("INSERT", StringComparison.OrdinalIgnoreCase));
    }

    [Fact] // the default still uses COPY
    public void UseBinaryImport_true_uses_COPY()
    {
        if (!RequireServer()) return;
        BulkInsertStatements(useBinaryImport: true, async: false)
            .Should().Contain(s => s.TrimStart().StartsWith("COPY", StringComparison.OrdinalIgnoreCase));
    }
}
