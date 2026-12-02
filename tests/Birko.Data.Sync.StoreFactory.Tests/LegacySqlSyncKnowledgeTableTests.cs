using Birko.Data.SQL.SqLite.Stores;
using Birko.Data.Stores;
using Birko.Data.Sync.Models;
using Birko.Data.Sync.Stores;
using Birko.Tests.Shared;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Birko.Data.Sync.StoreFactory.Tests;

/// <summary>
/// TASK-1041 — a <c>SyncKnowledge</c> table the deleted <c>Birko.Data.Sync.Sql</c> package wrote, against the factory store.
/// <c>Fixtures/LegacySqLiteSyncKnowledgeDatabase.sql</c> is that package's SQLite database, dumped from rows it wrote, before it
/// was deleted. It reads as is. Writing needs one step: that model's <c>Id</c> column is <c>NOT NULL</c> with no default
/// (the package always wrote 0), and the new model does not map it, so the column is dropped first; written down in
/// Birko.Data.Sync's CLAUDE.md.
/// </summary>
public sealed class LegacySqlSyncKnowledgeTableTests : IDisposable
{
    private readonly string _dir = TestTempDirectory.Create("task1041-legacy");

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        TestTempDirectory.Delete(_dir);
    }

    private string Database()
    {
        var db = Path.Combine(_dir, "legacy.db");
        Execute(db, File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "LegacySqLiteSyncKnowledgeDatabase.sql")));
        return db;
    }

    private static void Execute(string db, string sql)
    {
        using var c = new SqliteConnection($"Data Source={db}");
        c.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    private static AsyncSyncKnowledgeStore Store(string db) => new(Birko.Data.Stores.StoreFactory.Create("SqLite", db, p => p.AddSqLite()));

    [Fact]
    public async Task Rows_the_SQL_package_wrote_read_as_they_are()
    {
        var store = Store(Database());

        var rows = (await store.ReadAsync(x => x.Scope == "items", null, null, null)).OrderBy(x => x.LastSyncedAt).ToList();

        rows.Should().HaveCount(2);
        rows[0].EntityGuid.Should().Be(Guid.Parse("11111111-2222-3333-4444-555555555555"));
        (rows[0].LocalVersion, rows[0].RemoteVersion, rows[0].IsLocalDeleted).Should().Be(("local-v1", "remote-v1", false));
        rows[1].IsLocalDeleted.Should().BeTrue();
        (await store.GetLastSyncTimeAsync("items", default)).Should().Be(new DateTime(2026, 11, 30, 11, 0, 0));
    }

    [Fact]
    public async Task Stamping_updates_the_rows_in_place()
    {
        var store = Store(Database());
        var stamp = new DateTime(2026, 12, 2, 9, 0, 0);

        (await store.SetLastSyncTimeAsync("items", stamp, default)).Should().Be(stamp);

        (await store.ReadAsync(x => x.Scope == "items", null, null, null)).Should().HaveCount(2).And.OnlyContain(x => x.LastSyncedAt == stamp);
    }

    [Fact]
    public async Task A_new_row_needs_the_unmapped_Id_column_dropped_first()
    {
        var db = Database();
        var store = Store(db);
        var row = store.CreateKnowledgeItem(Guid.NewGuid(), "l", "r", new SyncOptions { Scope = "items" });

        var before = () => store.CreateAsync(row);
        await before.Should().ThrowAsync<Exception>("the legacy Id column is NOT NULL with no default");

        SqliteConnection.ClearAllPools();
        Execute(db, "ALTER TABLE \"SyncKnowledge\" DROP COLUMN \"Id\";");
        var after = Store(db);
        await after.CreateAsync(store.CreateKnowledgeItem(Guid.NewGuid(), "l", "r", new SyncOptions { Scope = "items" }));

        (await after.ReadAsync(x => x.Scope == "items", null, null, null)).Should().HaveCount(3);
    }
}
