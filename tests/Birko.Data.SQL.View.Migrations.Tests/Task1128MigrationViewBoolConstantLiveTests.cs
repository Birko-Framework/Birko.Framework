using System;
using System.Data.Common;
using System.IO;
using Birko.Data.Migrations.SQL.Context;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.MSSql.Stores;
using Birko.Data.SQL.SqLite.Stores;
using Birko.Data.SQL.View.Migrations;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.SQL.View.Migrations.Tests;

/// <summary>
/// TASK-1128: a view a migration creates writes a bool constant in its join in the connector's dialect. ViewSqlGenerator
/// passed the builder no bool renderer, so it wrote <c>TRUE</c> / <c>FALSE</c> even for SQL Server, which refuses them in a
/// comparison: "Invalid column name 'TRUE'", measured on SQL Server 2022 before the fix. The SQL Server case needs <c>BIRKO_MSSQL_HOST</c>
/// (skipped without it, a failure with <c>BIRKO_REQUIRE_LIVE</c>); the SQLite case runs everywhere.
/// </summary>
public sealed class Task1128MigrationViewBoolConstantLiveTests(ITestOutputHelper output) : IDisposable
{
    [Table("T1128Persons")]
    public class T1128Person : Birko.Data.Models.AbstractModel
    {
        public string Name { get; set; } = null!;
        public bool Active { get; set; }
    }

    [Table("T1128Orders")]
    public class T1128Order : Birko.Data.Models.AbstractModel
    {
        public Guid PersonId { get; set; }
        public int Amount { get; set; }
    }

    /// <summary>The orders of active people: the key join, and on the same pair the constant <c>Active = true</c>.</summary>
    [View(typeof(T1128Order), typeof(T1128Person), nameof(T1128Order.PersonId), nameof(T1128Person.Guid), name: "T1128ActiveOrders")]
    [View(typeof(T1128Order), typeof(T1128Person), true, nameof(T1128Person.Active), name: "T1128ActiveOrders")]
    public class T1128ActiveOrdersView
    {
        [ViewField(typeof(T1128Order), nameof(T1128Order.Amount))]
        public int Amount { get; set; }
    }

    private readonly string _path = Path.Combine(Path.GetTempPath(), $"birko-t1128-{Guid.NewGuid():N}.db");
    private AbstractConnector? _mssql;

    public void Dispose()
    {
        if (_mssql != null)
            foreach (var sql in new[] { "DROP VIEW IF EXISTS [T1128ActiveOrders]", "DROP TABLE IF EXISTS [T1128Orders]", "DROP TABLE IF EXISTS [T1128Persons]" })
                Run(_mssql, sql);
        foreach (var f in new[] { _path, _path + "-wal", _path + "-shm" })
            try { File.Delete(f); } catch { }
    }

    private static void Run(AbstractConnector connector, string sql)
    {
        using var connection = connector.CreateConnection(connector.Settings!);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    /// <summary>Seeds two active people and one inactive, one order each; creates the view through a migration; counts it.</summary>
    private static long CreateAndCount(AbstractConnector connector, string providerName, string quotedView)
    {
        connector.CreateTable(new[] { typeof(T1128Person), typeof(T1128Order) });
        for (var i = 1; i <= 3; i++)
        {
            var person = new T1128Person { Guid = Guid.NewGuid(), Name = "p" + i, Active = i != 2 };
            connector.Insert(typeof(T1128Person), person);
            connector.Insert(typeof(T1128Order), new T1128Order { Guid = Guid.NewGuid(), PersonId = person.Guid!.Value, Amount = 10 * i });
        }

        using var connection = connector.CreateConnection(connector.Settings!);
        connection.Open();
        using (var tx = connection.BeginTransaction())
        {
            new SqlMigrationContext(connection, tx, providerName, connector).CreateView(typeof(T1128ActiveOrdersView));
            tx.Commit();
        }
        using var count = connection.CreateCommand();
        count.CommandText = "SELECT COUNT(*) FROM " + quotedView;
        return Convert.ToInt64(count.ExecuteScalar());
    }

    [Fact]
    public void On_SQL_Server_the_bool_constant_is_written_as_1_and_the_view_is_created()
    {
        var host = Environment.GetEnvironmentVariable("BIRKO_MSSQL_HOST");
        if (string.IsNullOrWhiteSpace(host))
        {
            var message = "SKIPPED: set BIRKO_MSSQL_HOST to run this live test; set BIRKO_REQUIRE_LIVE to make its absence a failure.";
            output.WriteLine(message);
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE"))) throw new InvalidOperationException(message);
            return;
        }
        _mssql = new MSSqlConnector(new MSSqlSettings(host, LiveDatabase.Name("MSSQL"),
            Environment.GetEnvironmentVariable("BIRKO_MSSQL_USER") ?? "sa",
            Environment.GetEnvironmentVariable("BIRKO_MSSQL_PASSWORD") ?? "Birko!Passw0rd",
            int.TryParse(Environment.GetEnvironmentVariable("BIRKO_MSSQL_PORT"), out var port) ? port : 1433) { TrustServerCertificate = true });
        Dispose();

        ViewSqlGenerator.GenerateCreateViewSql(typeof(T1128ActiveOrdersView), connector: _mssql)
            .Should().NotContain("TRUE", "SQL Server refuses TRUE / FALSE in a comparison");

        CreateAndCount(_mssql, "mssql", "[T1128ActiveOrders]").Should().Be(2, "p1 and p3 are active");
    }

    [Fact]
    public void On_SQLite_the_view_keeps_only_the_active_rows()
    {
        var connector = new SqLiteConnector(new SqLiteSettings(Path.GetDirectoryName(_path)!, Path.GetFileName(_path)));
        CreateAndCount(connector, "sqlite", "\"T1128ActiveOrders\"").Should().Be(2, "p1 and p3 are active");
    }
}
