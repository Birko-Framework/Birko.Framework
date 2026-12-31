using System;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.Patterns.IndexManagement;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.Connectors;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;
using Birko.Data.SQL.PostgreSQL.IndexManagement;

namespace Birko.Data.SQL.PostgreSQL.Tests;

/// <summary>
/// TASK-1171 (SH-L215) on PostgreSQL: an index created in a rolled-back transaction is gone. Gated on BIRKO_PG_HOST; set BIRKO_REQUIRE_LIVE to make its absence a failure.
/// </summary>
public class Task1171IndexDdlTransactionLiveTests
{
    private static string? Host => Environment.GetEnvironmentVariable("BIRKO_PG_HOST");
    private static int Port => int.TryParse(Environment.GetEnvironmentVariable("BIRKO_PG_PORT"), out var p) ? p : 5432;
    private static string User => Environment.GetEnvironmentVariable("BIRKO_PG_USER") ?? "postgres";
    private static string Password => Environment.GetEnvironmentVariable("BIRKO_PG_PASSWORD") ?? "postgres";
    private static string Database => LiveDatabase.Dedicated("PG", "task1171");
    private readonly ITestOutputHelper _output;
    public Task1171IndexDdlTransactionLiveTests(ITestOutputHelper output) => _output = output;

    private bool RequireServer()
    {
        if (!string.IsNullOrWhiteSpace(Host)) return true;
        const string message = "SKIPPED: no live PostgreSQL. Set BIRKO_PG_HOST; set BIRKO_REQUIRE_LIVE to make its absence a failure.";
        _output.WriteLine(message);
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE"))) throw new InvalidOperationException(message);
        return false;
    }

    [Table("T1171Rows")]
    public class Row : AbstractModel { [System.ComponentModel.DataAnnotations.MaxLength(100)] public string? Name { get; set; } } // indexable on every server

    private sealed class Rollback : Exception { }

    private static IndexDefinition ByName() => new() { Name = "IX_T1171_Name", Fields = new[] { IndexField.Ascending("Name") } };

    private (PostgreSQLConnector Connector, PostgreSqlIndexManager Manager) Fresh()
    {
        var connector = (PostgreSQLConnector)DataBase.GetConnector<PostgreSQLConnector>(new Birko.Data.SQL.PostgreSQL.Stores.PostgreSqlSettings(Host!, Database, User, Password) { Port = Port });
        connector.DropTable(new[] { typeof(Row) });
        connector.CreateTable(new[] { typeof(Row) });
        return (connector, new PostgreSqlIndexManager(connector));
    }

    [Fact]
    public async Task An_index_created_in_a_rolled_back_transaction_is_gone()
    {
        if (!RequireServer()) return;
        var (connector, manager) = Fresh();

        var act = () => connector.RunInTransactionAsync(async _ =>
        {
            await manager.CreateAsync(ByName(), "T1171Rows");
            (await manager.ExistsAsync("IX_T1171_Name", "T1171Rows")).Should().BeTrue("the uncommitted index is visible inside");
            throw new Rollback();
        });

        await act.Should().ThrowAsync<Rollback>();
        (await manager.ExistsAsync("IX_T1171_Name", "T1171Rows")).Should().BeFalse("the index rolled back with the transaction");
    }
}
