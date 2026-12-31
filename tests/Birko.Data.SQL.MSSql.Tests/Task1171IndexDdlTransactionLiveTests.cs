using System;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.Patterns.IndexManagement;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.Connectors;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;
using Birko.Data.SQL.MSSql.IndexManagement;

namespace Birko.Data.SQL.MSSql.Tests;

/// <summary>
/// TASK-1171 (SH-L215) on SQL Server: an index created in a rolled-back transaction is gone. Gated on BIRKO_MSSQL_HOST; set BIRKO_REQUIRE_LIVE to make its absence a failure.
/// </summary>
public class Task1171IndexDdlTransactionLiveTests
{
    private static string? Host => Environment.GetEnvironmentVariable("BIRKO_MSSQL_HOST");
    private static int Port => int.TryParse(Environment.GetEnvironmentVariable("BIRKO_MSSQL_PORT"), out var p) ? p : 1433;
    private static string User => Environment.GetEnvironmentVariable("BIRKO_MSSQL_USER") ?? "sa";
    private static string Password => Environment.GetEnvironmentVariable("BIRKO_MSSQL_PASSWORD") ?? "Birko!Passw0rd";
    private static string Database => LiveDatabase.Dedicated("MSSQL", "task1171");
    private readonly ITestOutputHelper _output;
    public Task1171IndexDdlTransactionLiveTests(ITestOutputHelper output) => _output = output;

    private bool RequireServer()
    {
        if (!string.IsNullOrWhiteSpace(Host)) return true;
        const string message = "SKIPPED: no live SQL Server. Set BIRKO_MSSQL_HOST; set BIRKO_REQUIRE_LIVE to make its absence a failure.";
        _output.WriteLine(message);
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE"))) throw new InvalidOperationException(message);
        return false;
    }

    [Table("T1171Rows")]
    public class Row : AbstractModel { [System.ComponentModel.DataAnnotations.MaxLength(100)] public string? Name { get; set; } } // indexable on every server

    private sealed class Rollback : Exception { }

    private static IndexDefinition ByName() => new() { Name = "IX_T1171_Name", Fields = new[] { IndexField.Ascending("Name") } };

    private (MSSqlConnector Connector, MSSqlIndexManager Manager) Fresh()
    {
        var connector = (MSSqlConnector)DataBase.GetConnector<MSSqlConnector>(new Birko.Data.SQL.MSSql.Stores.MSSqlSettings(Host!, Database, User, Password, Port) { TrustServerCertificate = true });
        connector.DropTable(new[] { typeof(Row) });
        connector.CreateTable(new[] { typeof(Row) });
        return (connector, new MSSqlIndexManager(connector));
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
