using System;
using System.Data.Common;
using System.IO;
using Birko.Data.Migrations;
using Birko.Data.Migrations.Context;
using Birko.Data.Migrations.SQL;
using Birko.Data.Migrations.SQL.Settings;
using Birko.Data.Models;
using Birko.Data.SQL;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.SqLite.Stores;
using Birko.Models.SQL.Mapping;
using FluentAssertions;
using Xunit;

namespace Birko.Data.Migrations.SQL.Tests;

/// <summary>TASK-178: SH-L194, L195 on SQLite, a temporary file per test.</summary>
public class Task178SqlMigrationTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"birko-t178-{Guid.NewGuid():N}.db");
    public void Dispose() { try { File.Delete(_dbPath); } catch { } }

    public class Gadget : AbstractModel { public string? Name { get; set; } }
    private sealed class GadgetMapping : IModelMapping<Gadget>
    {
        public void Configure(ModelMap<Gadget> map)
        {
            map.ToTable("Gadgets178").HasPrimary(x => x.Guid).HasUnique(x => x.Guid);
            map.Property(x => x.Name);
        }
    }
    private sealed class Failing : IMigration
    {
        public long Version => 2; public string Name => "fails"; public string Description => Name; public DateTime CreatedAt => new(2026, 1, 1);
        public void Up(IMigrationContext context) => throw new InvalidOperationException("boom");
        public void Down(IMigrationContext context) { }
    }

    private AbstractConnector Connector()
    {
        var registry = new ModelMapRegistry();
        registry.Register(new GadgetMapping());
        registry.ApplyToDatabase();
        return DataBase.GetConnector<SqLiteConnector>(new SqLiteSettings(Path.GetDirectoryName(_dbPath)!, Path.GetFileName(_dbPath)));
    }

    private static long Count(DbConnection conn, string sql)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        return Convert.ToInt64(cmd.ExecuteScalar());
    }

    [Fact] // SH-L194
    public void Recording_a_version_twice_keeps_one_row()
    {
        var connector = Connector();
        var runner = new SqlMigrationRunner(connector);
        runner.Initialize();
        var migration = new CreateTablesMigration(connector, new[] { typeof(Gadget) }, version: 7);
        runner.Store.RecordMigration(migration);
        ((Action)(() => runner.Store.RecordMigration(migration))).Should().NotThrow();
        using var conn = connector.CreateConnection(connector.Settings);
        conn.Open();
        Count(conn, "SELECT COUNT(*) FROM \"__Migrations\" WHERE \"Version\" = 7").Should().Be(1);
    }

    [Fact] // SH-L195
    public void Tables_created_in_a_failed_transactional_batch_are_rolled_back()
    {
        var connector = Connector();
        var runner = new SqlMigrationRunner(connector, new SqlMigrationSettings { UseTransaction = true });
        runner.RegisterMigrations(new CreateTablesMigration(connector, new[] { typeof(Gadget) }), new Failing());
        runner.Initialize();

        var act = () => runner.Migrate();

        act.Should().Throw<Exception>();
        using var conn = connector.CreateConnection(connector.Settings);
        conn.Open();
        Count(conn, "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='Gadgets178'").Should().Be(0, "the table joined the runner's transaction");
        runner.CurrentVersion.Should().Be(0);
    }

    [Fact] // SH-L195: the success half; without the boundary the connector's own connection waited on the runner's lock
    public void Tables_are_created_inside_a_transactional_batch()
    {
        var connector = Connector();
        var runner = new SqlMigrationRunner(connector, new SqlMigrationSettings { UseTransaction = true });
        runner.RegisterMigrations(new CreateTablesMigration(connector, new[] { typeof(Gadget) }));
        runner.Initialize();

        runner.Migrate().Success.Should().BeTrue();

        using var conn = connector.CreateConnection(connector.Settings);
        conn.Open();
        Count(conn, "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='Gadgets178'").Should().Be(1);
        runner.CurrentVersion.Should().Be(1);
    }
}
