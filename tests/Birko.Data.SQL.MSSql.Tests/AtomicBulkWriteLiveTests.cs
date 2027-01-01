using System;
using System.Linq;
using System.Threading.Tasks;
using Birko.Data.Exceptions;
using Birko.Data.SQL.Stores;
using System.Threading.Tasks;
using Birko.Data.Models;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.MSSql.Stores;
using FluentAssertions;
using Microsoft.Data.SqlClient;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.SQL.MSSql.Tests;

/// <summary>
/// SH-M028 (TASK-629) on SQL Server: a bulk collection write outside a boundary is one transaction. Measured by rows, and on
/// the provider's own bulk paths, which a portable test double would not exercise.
/// </summary>
/// <remarks>Gated on the provider's host variable; set <c>BIRKO_REQUIRE_LIVE</c> so a missing server fails.</remarks>
public class AtomicBulkWriteLiveTests
{
    private static string? Host => Environment.GetEnvironmentVariable("BIRKO_MSSQL_HOST");
    private static int Port => int.TryParse(Environment.GetEnvironmentVariable("BIRKO_MSSQL_PORT"), out var p) ? p : 1433;
    private static string User => Environment.GetEnvironmentVariable("BIRKO_MSSQL_USER") ?? "sa";
    private static string Password => Environment.GetEnvironmentVariable("BIRKO_MSSQL_PASSWORD") ?? "Birko!Passw0rd";
    private static string Database => LiveDatabase.Dedicated("MSSQL", "atomicbulkwrite");
    private static bool RequireLive => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE"));

    private readonly ITestOutputHelper _output;

    public AtomicBulkWriteLiveTests(ITestOutputHelper output) => _output = output;

    private bool RequireServer()
    {
        if (!string.IsNullOrWhiteSpace(Host)) return true;
        const string message = "SKIPPED: no live SQL Server. Set BIRKO_MSSQL_HOST to exercise this test; "
                             + "set BIRKO_REQUIRE_LIVE to make its absence a failure.";
        _output.WriteLine(message);
        if (RequireLive) throw new InvalidOperationException(message);
        return false;
    }

    private static MSSqlSettings Settings() => new(Host!, Database, User, Password, Port)
    {
        TrustServerCertificate = true
    };

    private static void Exec(string sql)
    {
        using var connection = new SqlConnection(Settings().GetConnectionString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    [Table("MsAtomic")]
    public class Row : AbstractModel
    {
        public string? Name { get; set; }
    }

    private DataBaseBulkStore<MSSqlConnector, Row> Store()
    {
        Exec("DROP TABLE IF EXISTS [MsAtomicChild]; DROP TABLE IF EXISTS [MsAtomic]");
        var store = new DataBaseBulkStore<MSSqlConnector, Row>();
        store.SetSettings(Settings());
        return store;
    }

    private AsyncDataBaseBulkStore<MSSqlConnector, Row> AsyncStore()
    {
        Exec("DROP TABLE IF EXISTS [MsAtomicChild]; DROP TABLE IF EXISTS [MsAtomic]");
        var store = new AsyncDataBaseBulkStore<MSSqlConnector, Row>();
        store.SetSettings(Settings());
        return store;
    }

    [Fact]
    public void A_bulk_create_that_fails_part_way_leaves_nothing_written()
    {
        if (!RequireServer()) return;
        var store = Store();
        var stored = new Row { Name = "stored" };
        store.Create(stored);

        var act = () => store.Create(new[] { new Row { Name = "first" }, new Row { Name = "second" }, new Row { Guid = stored.Guid, Name = "dup" } });

        act.Should().Throw<StoreException>();
        store.Read(x => x.Name != null, null, null, null).Select(r => r.Name).Should().Equal("stored");
    }

    [Fact]
    public async Task An_async_bulk_create_that_fails_part_way_leaves_nothing_written()
    {
        if (!RequireServer()) return;
        var store = AsyncStore();
        var stored = new Row { Name = "stored" };
        await store.CreateAsync(stored);

        var act = () => store.CreateAsync(new[] { new Row { Name = "first" }, new Row { Name = "second" }, new Row { Guid = stored.Guid, Name = "dup" } });

        await act.Should().ThrowAsync<StoreException>();
        (await store.ReadAsync(x => x.Name != null, null, null, null)).Select(r => r.Name).Should().Equal("stored");
    }

    // ---- TASK-1178 (CR-M138): update and delete fail part way, after two rows succeeded, and leave nothing changed ----

    private static Row[] Seeded(Action<Row> create)
    {
        var rows = new[] { new Row { Name = "a" }, new Row { Name = "b" }, new Row { Name = "c" } };
        foreach (var r in rows) create(r);
        return rows;
    }

    /// <summary>The third row's new name breaks a CHECK constraint, so the statement for it fails after two succeeded.</summary>
    private static void RefuseName(string name) => Exec($"ALTER TABLE [MsAtomic] ADD CONSTRAINT [CK_MsAtomic_Name] CHECK ([Name] <> N'{name}')");

    /// <summary>A child row references the third row, so deleting it fails after two deletes succeeded.</summary>
    private static void Pin(Row row) => Exec(
        "CREATE TABLE [MsAtomicChild] ([Id] int PRIMARY KEY, [Parent] uniqueidentifier NOT NULL REFERENCES [MsAtomic]([Guid])); "
        + $"INSERT INTO [MsAtomicChild] VALUES (1, '{row.Guid}')");

    [Fact]
    public void A_bulk_update_that_fails_part_way_leaves_nothing_changed()
    {
        if (!RequireServer()) return;
        var store = Store();
        var rows = Seeded(r => store.Create(r));
        RefuseName("bad");
        rows[0].Name = "a2"; rows[1].Name = "b2"; rows[2].Name = "bad";

        var act = () => store.Update(rows);

        act.Should().Throw<Exception>(); // a CHECK / FK failure is the SqlException itself (rule 9: rewrapped only where it earns something)
        store.Read(x => x.Name != null, null, null, null).Select(r => r.Name).Should().BeEquivalentTo(new[] { "a", "b", "c" });
    }

    [Fact]
    public async Task An_async_bulk_update_that_fails_part_way_leaves_nothing_changed()
    {
        if (!RequireServer()) return;
        var store = AsyncStore();
        var rows = Seeded(r => store.CreateAsync(r).GetAwaiter().GetResult());
        RefuseName("bad");
        rows[0].Name = "a2"; rows[1].Name = "b2"; rows[2].Name = "bad";

        var act = () => store.UpdateAsync(rows);

        await act.Should().ThrowAsync<Exception>(); // the SqlException itself, as above
        (await store.ReadAsync(x => x.Name != null, null, null, null)).Select(r => r.Name).Should().BeEquivalentTo(new[] { "a", "b", "c" });
    }

    [Fact]
    public void A_bulk_delete_that_fails_part_way_leaves_every_row()
    {
        if (!RequireServer()) return;
        var store = Store();
        var rows = Seeded(r => store.Create(r));
        Pin(rows[2]);

        var act = () => store.Delete(rows);

        act.Should().Throw<Exception>(); // a CHECK / FK failure is the SqlException itself (rule 9: rewrapped only where it earns something)
        store.Read(x => x.Name != null, null, null, null).Should().HaveCount(3);
    }

    [Fact]
    public async Task An_async_bulk_delete_that_fails_part_way_leaves_every_row()
    {
        if (!RequireServer()) return;
        var store = AsyncStore();
        var rows = Seeded(r => store.CreateAsync(r).GetAwaiter().GetResult());
        Pin(rows[2]);

        var act = () => store.DeleteAsync(rows);

        await act.Should().ThrowAsync<Exception>(); // the SqlException itself, as above
        (await store.ReadAsync(x => x.Name != null, null, null, null)).Should().HaveCount(3);
    }

    /// <summary>TASK-555 kept: the stored items are written, then the missing ones reported; the transaction commits.</summary>
    [Fact]
    public async Task A_bulk_update_with_a_missing_item_still_writes_the_stored_ones()
    {
        if (!RequireServer()) return;
        var store = AsyncStore();
        var a = new Row { Name = "a" };
        await store.CreateAsync(a);
        a.Name = "a2";

        var act = () => store.UpdateAsync(new[] { a, new Row { Guid = Guid.NewGuid(), Name = "missing" } });

        await act.Should().ThrowAsync<EntityNotFoundException>();
        (await store.ReadFirstAsync(x => x.Guid == a.Guid))!.Name.Should().Be("a2");
    }
}
