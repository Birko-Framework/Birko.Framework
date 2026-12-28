using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.PostgreSQL.Stores;
using FluentAssertions;
using Npgsql;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.SQL.PostgreSQL.Tests;

/// <summary>
/// TASK-1028 (the user's decision, 2026-12-28), live PostgreSQL: a write to a <c>[UtcField]</c> column still <c>timestamp</c>
/// (TASK-1027's type change not applied) is refused on a session whose time zone is not UTC, naming the column and the repair;
/// before, PostgreSQL stored the instant shifted by the zone's offset with no error (00:30Z as 01:30 in Europe/Bratislava).
/// On a UTC session, and after the type change, the write succeeds.
/// </summary>
public class Task1028UtcWriteGuardLiveTests(ITestOutputHelper output)
{
    private const string TableName = "T1028Rows";
    private static readonly DateTime At = new(2026, 10, 31, 0, 30, 0, DateTimeKind.Utc);

    [Table(TableName)]
    public class Row : AbstractModel
    {
        [UtcField]
        public DateTime At { get; set; }
    }

    private static string? Host => Environment.GetEnvironmentVariable("BIRKO_PG_HOST");
    private static int Port => int.TryParse(Environment.GetEnvironmentVariable("BIRKO_PG_PORT"), out var p) ? p : 5432;
    private static PostgreSqlSettings Settings(string db) => new(Host!, db, "postgres", "postgres") { Port = Port };

    private bool Live()
    {
        if (!string.IsNullOrWhiteSpace(Host)) return true;
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE"))) throw new InvalidOperationException("no live PostgreSQL");
        return false;
    }

    /// <summary>A fresh database whose sessions use <paramref name="zone"/>, holding the table with a wall-clock column.</summary>
    private static async Task<string> Prepare(string suffix, string zone)
    {
        var db = LiveDatabase.Dedicated("PG", suffix);
        var store = new AsyncPostgreSQLStore<Row>();
        store.SetSettings(Settings(db));   // creates the database on first use
        await using (var admin = new NpgsqlConnection(Settings("postgres").GetConnectionString()))
        {
            await admin.OpenAsync();
            await using var cmd = admin.CreateCommand();
            cmd.CommandText = $"SELECT 1 FROM pg_database WHERE datname = '{db}'";
            if (await cmd.ExecuteScalarAsync() == null) { cmd.CommandText = $"CREATE DATABASE \"{db}\""; await cmd.ExecuteNonQueryAsync(); }
            cmd.CommandText = $"ALTER DATABASE \"{db}\" SET timezone TO '{zone}'";
            await cmd.ExecuteNonQueryAsync();
        }
        await using (var conn = new NpgsqlConnection(Settings(db).GetConnectionString()))
        {
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = $"DROP TABLE IF EXISTS \"{TableName}\"; CREATE TABLE \"{TableName}\" (Guid UUID NOT NULL PRIMARY KEY, At TIMESTAMP NOT NULL)";
            await cmd.ExecuteNonQueryAsync();
        }
        NpgsqlConnection.ClearPool(new NpgsqlConnection(Settings(db).GetConnectionString()));
        return db;
    }

    private static async Task<DateTime> StoredWallClock(string db)
    {
        await using var conn = new NpgsqlConnection(Settings(db).GetConnectionString());
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT At::text FROM \"{TableName}\" LIMIT 1";
        return DateTime.Parse((string)(await cmd.ExecuteScalarAsync())!, System.Globalization.CultureInfo.InvariantCulture);
    }

    [Fact]
    public async Task A_write_into_a_wall_clock_column_on_a_non_UTC_session_is_refused_until_the_type_changes()
    {
        if (!Live()) return;
        var db = await Prepare("task1028bratislava", "Europe/Bratislava");
        var store = new AsyncPostgreSQLStore<Row>();
        store.SetSettings(Settings(db));

        var watch = Stopwatch.StartNew();
        var write = async () => await store.CreateAsync(new Row { At = At });
        (await write.Should().ThrowAsync<InvalidOperationException>())
            .Which.Message.Should().Contain("At").And.Contain("TIMESTAMPTZ").And.Contain("Europe/Bratislava");
        output.WriteLine($"refused after {watch.ElapsedMilliseconds} ms (first write: catalogue + time zone queries)");
        (await store.CountAsync()).Should().Be(0, "nothing was written; reads are allowed");

        await using (var conn = new NpgsqlConnection(Settings(db).GetConnectionString()))
        {
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = $"ALTER TABLE \"{TableName}\" ALTER COLUMN At TYPE TIMESTAMPTZ USING At AT TIME ZONE 'UTC'";
            await cmd.ExecuteNonQueryAsync();
        }
        watch.Restart();
        var guid = await store.CreateAsync(new Row { At = At });
        output.WriteLine($"after the repair: written in {watch.ElapsedMilliseconds} ms (check passes, then remembered)");
        watch.Restart();
        await store.CreateAsync(new Row { At = At });
        output.WriteLine($"next write: {watch.ElapsedMilliseconds} ms (no check)");
        (await store.ReadAsync(guid))!.At.Should().Be(At);
    }

    /// <summary>The same table mapped a second time without the [UtcField] (TASK-1027's shape), loaded first: a filtered
    /// PropertyUpdate through the [UtcField] mapping is still refused (it reached only the by-name funnel, which skips a table
    /// with two mappings), and the wall-clock mapping still writes.</summary>
    [Fact]
    public async Task A_filtered_update_through_the_UTC_mapping_is_refused_when_a_second_mapping_is_loaded()
    {
        if (!Live()) return;
        var db = await Prepare("task1028twomaps", "Europe/Bratislava");
        var wall = new AsyncPostgreSQLStore<WallRow>();
        wall.SetSettings(Settings(db));
        var guid = await wall.CreateAsync(new WallRow { At = new DateTime(2026, 10, 31, 1, 30, 0) });   // a wall clock: allowed

        var store = new AsyncPostgreSQLStore<Row>();
        store.SetSettings(Settings(db));
        var update = async () => await store.UpdateAsync(x => x.Guid == guid, new Birko.Data.Stores.PropertyUpdate<Row>().Set(x => x.At, At));
        (await update.Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Contain("TIMESTAMPTZ");
        (await StoredWallClock(db)).Should().Be(new DateTime(2026, 10, 31, 1, 30, 0), "nothing was written");
    }

    [Table(TableName)]
    public class WallRow : AbstractModel
    {
        public DateTime At { get; set; }
    }

    [Fact]
    public async Task On_a_UTC_session_the_write_into_a_wall_clock_column_is_stored_unshifted()
    {
        if (!Live()) return;
        var db = await Prepare("task1028utc", "Etc/UCT");
        var store = new AsyncPostgreSQLStore<Row>();
        store.SetSettings(Settings(db));

        await store.CreateAsync(new Row { At = At });

        (await StoredWallClock(db)).Should().Be(new DateTime(2026, 10, 31, 0, 30, 0), "a UTC session converts nothing");
    }
}
