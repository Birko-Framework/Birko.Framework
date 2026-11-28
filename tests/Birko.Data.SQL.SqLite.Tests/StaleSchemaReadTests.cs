using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.SqLite.Stores;
using Birko.Data.Stores;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Birko.Data.SQL.SqLite.Tests;

/// <summary>
/// TASK-942: a read whose pooled handle carries a schema image older than a committed <c>CREATE TABLE</c> gets
/// "no such table" for a table that exists, and the reader's missing-table rule (TASK-285) answered it as empty.
/// DraCode's deterministic recipe (its TASK-177): the pool's only idle handle loads the schema without the table,
/// another connection creates it and inserts, and a third holds <c>BEGIN EXCLUSIVE</c>, so SQLite cannot re-read
/// the schema cookie and reports the stale miss instead of re-preparing.
/// </summary>
public class StaleSchemaReadTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"birko-stale-{Guid.NewGuid():N}");
    private static int _seq;

    public StaleSchemaReadTests() => Directory.CreateDirectory(_root);

    /// <remarks>No process-wide pool clear: see [[TASK-276]].</remarks>
    public void Dispose() => TestTempDirectory.Delete(_root);

    [Table("StaleRows")]
    public class StaleRow : AbstractDatabaseModel
    {
        public string? Value { get; set; }
    }

    private SqLiteSettings Fresh(string? journalMode)
        => new(_root, $"stale{Interlocked.Increment(ref _seq)}.db") { JournalMode = journalMode };

    private static SqliteConnection Unpooled(SqLiteSettings settings)
    {
        var db = new SqliteConnection(settings.GetConnectionString() + ";Pooling=False");
        db.Open();
        return db;
    }

    private static void Exec(SqliteConnection db, string sql)
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    /// <summary>
    /// Leaves the store initialised, the table holding one row, the pool's only idle handle carrying a schema image
    /// without the table, and an exclusive lock held on the returned connection (dispose it to release).
    /// </summary>
    private static async Task<SqliteConnection> MakeStaleAsync(SqLiteSettings settings, IAsyncStore<StaleRow> store)
    {
        await store.CreateAsync(new StaleRow { Value = "present" });
        string ddl;
        using (var db = Unpooled(settings))
        {
            using var cmd = db.CreateCommand();
            cmd.CommandText = "SELECT sql FROM sqlite_master WHERE type = 'table' AND name = 'StaleRows'";
            ddl = (string)cmd.ExecuteScalar()!;
            Exec(db, "CREATE TABLE KeptRows AS SELECT * FROM StaleRows");
            Exec(db, "DROP TABLE StaleRows");
        }

        // One pooled handle, and it loads the schema while the table is absent.
        using (var probe = new SqliteConnection(settings.GetConnectionString()))
        {
            SqliteConnection.ClearPool(probe);
            probe.Open();
            Exec(probe, "SELECT count(*) FROM sqlite_master");
        }

        using (var db = Unpooled(settings))
        {
            Exec(db, ddl);
            Exec(db, "INSERT INTO StaleRows SELECT * FROM KeptRows");
        }

        var locker = Unpooled(settings);
        Exec(locker, "BEGIN EXCLUSIVE");
        return locker;
    }

    private static async Task<long> RowsOnDisk(SqLiteSettings settings)
    {
        using var db = Unpooled(settings);
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT count(*) FROM StaleRows";
        return await Task.FromResult((long)cmd.ExecuteScalar()!);
    }

    public static TheoryData<string?> NotWal => new() { "DELETE", null };

    [Theory]
    [MemberData(nameof(NotWal))]
    public async Task Off_WAL_an_async_read_of_a_table_with_rows_does_not_answer_empty(string? journalMode)
    {
        var settings = Fresh(journalMode);
        var store = new AsyncSQLiteStore<StaleRow>();
        store.SetSettings(settings);

        var locker = await MakeStaleAsync(settings, store);
        var reading = Task.Run(async () => (await store.CountAsync(), (await store.ReadAsync(ct: CancellationToken.None)).ToArray()));
        await Task.Delay(500);
        locker.Dispose(); // released after the read has met it
        var (count, rows) = await reading.WaitAsync(TimeSpan.FromSeconds(60));

        (await RowsOnDisk(settings)).Should().Be(1, "the premise: the table exists and holds a row");
        count.Should().Be(1, "a table with one row must not count as missing");
        rows.Should().ContainSingle().Which.Value.Should().Be("present");
    }

    [Theory]
    [MemberData(nameof(NotWal))]
    public async Task Off_WAL_a_sync_read_of_a_table_with_rows_does_not_answer_empty(string? journalMode)
    {
        var settings = Fresh(journalMode);
        var asyncStore = new AsyncSQLiteStore<StaleRow>();
        asyncStore.SetSettings(settings);
        var store = new SQLiteStore<StaleRow>();
        store.SetSettings(settings);
        store.Init();

        var locker = await MakeStaleAsync(settings, asyncStore);
        var reading = Task.Run(() => (store.Count(), store.Read(filter: null).ToArray()));
        await Task.Delay(500);
        locker.Dispose();
        var (count, rows) = await reading.WaitAsync(TimeSpan.FromSeconds(60));

        count.Should().Be(1, "the sync count takes its own code path and must not count the table as missing");
        rows.Should().ContainSingle().Which.Value.Should().Be("present");
    }

    /// <summary>The retry must not turn a table that really is missing into an error: it still reads as empty (TASK-285).</summary>
    [Theory]
    [MemberData(nameof(NotWal))]
    public async Task A_table_that_really_is_missing_still_reads_empty(string? journalMode)
    {
        var settings = Fresh(journalMode);
        var store = new AsyncSQLiteStore<StaleRow>();
        store.SetSettings(settings);
        await store.InitAsync();
        using (var db = Unpooled(settings)) Exec(db, "DROP TABLE StaleRows");

        (await store.CountAsync()).Should().Be(0);
        (await store.ReadAsync(ct: CancellationToken.None)).Should().BeEmpty();
    }

    [Fact]
    public async Task On_WAL_the_same_recipe_reads_the_row()
    {
        var settings = Fresh("WAL");
        var store = new AsyncSQLiteStore<StaleRow>();
        store.SetSettings(settings);

        long count;
        using (await MakeStaleAsync(settings, store))
        {
            count = await store.CountAsync();
        }

        count.Should().Be(1, "the control: on WAL a reader is not blocked, so SQLite re-reads the schema");
    }
}
