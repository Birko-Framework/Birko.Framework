using System;
using System.IO;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.Patterns.IndexManagement;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.SQLite.IndexManagement;
using Birko.Data.SQL.SqLite.Stores;
using FluentAssertions;
using Xunit;

namespace Birko.Data.SQL.SqLite.Tests;

/// <summary>
/// TASK-1171 (SH-L215): index create, drop and exists run inside the caller's open transaction, so a rolled-back unit of work
/// leaves no index behind. They ran on a connection of their own and committed.
/// </summary>
public class Task1171IndexDdlTransactionTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"birko-t1171-{Guid.NewGuid():N}");
    public void Dispose() => TestTempDirectory.Delete(_root);

    [Table("T1171Rows")]
    public class Row : AbstractModel { public string? Name { get; set; } }

    private sealed class Rollback : Exception { }

    private static IndexDefinition ByName() => new() { Name = "IX_T1171_Name", Fields = new[] { IndexField.Ascending("Name") } };

    [Fact]
    public async Task An_index_created_in_a_rolled_back_transaction_is_gone()
    {
        var connector = (Birko.Data.SQL.Connectors.SqLiteConnector)new SqLiteSqlStoreFactory(new SqLiteSettings(_root, "t.db")).GetConnector();
        connector.CreateTable(new[] { typeof(Row) });
        var manager = new SqLiteIndexManager(connector);

        var act = () => connector.RunInTransactionAsync(async _ =>
        {
            await manager.CreateAsync(ByName(), "T1171Rows");
            (await manager.ExistsAsync("IX_T1171_Name", "T1171Rows")).Should().BeTrue("the uncommitted index is visible inside");
            throw new Rollback();
        });

        await act.Should().ThrowAsync<Rollback>();
        (await manager.ExistsAsync("IX_T1171_Name", "T1171Rows")).Should().BeFalse("the index rolled back with the transaction");
    }

    [Fact]
    public async Task Outside_a_transaction_the_index_is_created_as_before()
    {
        var connector = (Birko.Data.SQL.Connectors.SqLiteConnector)new SqLiteSqlStoreFactory(new SqLiteSettings(_root, "u.db")).GetConnector();
        connector.CreateTable(new[] { typeof(Row) });
        var manager = new SqLiteIndexManager(connector);

        await manager.CreateAsync(ByName(), "T1171Rows");

        (await manager.ExistsAsync("IX_T1171_Name", "T1171Rows")).Should().BeTrue();
    }
}
