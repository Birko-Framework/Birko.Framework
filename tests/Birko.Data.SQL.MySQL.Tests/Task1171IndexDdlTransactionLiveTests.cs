using System;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.Patterns.IndexManagement;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.Connectors;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;
using Birko.Data.SQL.MySQL.IndexManagement;

namespace Birko.Data.SQL.MySQL.Tests;

/// <summary>
/// TASK-1171 (SH-L215) on MySQL: DDL is not transactional (rule 35), so an index commits on its own connection and never commits the caller's transaction. Gated on BIRKO_MYSQL_HOST; set BIRKO_REQUIRE_LIVE to make its absence a failure.
/// </summary>
public class Task1171IndexDdlTransactionLiveTests
{
    private static string? Host => Environment.GetEnvironmentVariable("BIRKO_MYSQL_HOST");
    private static int Port => int.TryParse(Environment.GetEnvironmentVariable("BIRKO_MYSQL_PORT"), out var p) ? p : 3306;
    private static string User => Environment.GetEnvironmentVariable("BIRKO_MYSQL_USER") ?? "root";
    private static string Password => Environment.GetEnvironmentVariable("BIRKO_MYSQL_PASSWORD") ?? "root";
    private static string Database => LiveDatabase.Dedicated("MYSQL", "task1171");
    private readonly ITestOutputHelper _output;
    public Task1171IndexDdlTransactionLiveTests(ITestOutputHelper output) => _output = output;

    private bool RequireServer()
    {
        if (!string.IsNullOrWhiteSpace(Host)) return true;
        const string message = "SKIPPED: no live MySQL. Set BIRKO_MYSQL_HOST; set BIRKO_REQUIRE_LIVE to make its absence a failure.";
        _output.WriteLine(message);
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE"))) throw new InvalidOperationException(message);
        return false;
    }

    [Table("T1171Rows")]
    public class Row : AbstractModel { [System.ComponentModel.DataAnnotations.MaxLength(100)] public string? Name { get; set; } } // indexable on every server

    [Table("T1171Other")]
    public class Other : AbstractModel { [System.ComponentModel.DataAnnotations.MaxLength(100)] public string? Name { get; set; } }

    private sealed class Rollback : Exception { }

    private static IndexDefinition ByName() => new() { Name = "IX_T1171_Name", Fields = new[] { IndexField.Ascending("Name") } };

    private (MySQLConnector Connector, MySqlIndexManager Manager) Fresh()
    {
        var connector = (MySQLConnector)DataBase.GetConnector<MySQLConnector>(new Birko.Data.SQL.MySQL.Stores.MySqlSettings(Host!, Database, User, Password, Port));
        connector.DropTable(new[] { typeof(Row), typeof(Other) });
        connector.CreateTable(new[] { typeof(Row), typeof(Other) });
        return (connector, new MySqlIndexManager(connector));
    }

    [Fact]
    public async Task An_index_commits_on_its_own_and_does_not_commit_the_callers_transaction()
    {
        if (!RequireServer()) return;
        var (connector, manager) = Fresh();

        var act = () => connector.RunInTransactionAsync(async context =>
        {
            using (var insert = context.Connection.CreateCommand())
            {
                insert.Transaction = context.Transaction;
                // Another table: on MySQL, DDL on a table the caller's open transaction has written waits for that transaction
                // (a metadata lock), and the index runs on its own connection, so it would wait until the lock times out.
                insert.CommandText = "INSERT INTO `T1171Other` (`Guid`, `Name`) VALUES ('" + Guid.NewGuid() + "', 'inside')";
                await insert.ExecuteNonQueryAsync();
            }
            await manager.CreateAsync(ByName(), "T1171Rows");
            throw new Rollback();
        });

        await act.Should().ThrowAsync<Rollback>();
        // MySQL commits an open transaction around DDL (rule 35), so the index runs on its own connection and survives the
        // rollback; issued on the caller's connection it would have committed the caller's insert too.
        (await manager.ExistsAsync("IX_T1171_Name", "T1171Rows")).Should().BeTrue("MySQL DDL commits independently");
        connector.DdlSurvivesRollback.Should().BeTrue();
        using var connection = connector.CreateConnection(connector.Settings);
        await connection.OpenAsync();
        using var count = connection.CreateCommand();
        count.CommandText = "SELECT COUNT(*) FROM `T1171Other`";
        Convert.ToInt64(await count.ExecuteScalarAsync()).Should().Be(0, "the caller's insert rolled back");
    }
}
