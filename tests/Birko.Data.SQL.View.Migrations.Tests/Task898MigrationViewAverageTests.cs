using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Birko.Configuration;
using Birko.Data.Migrations.SQL.Context;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.MSSql.Stores;
using Birko.Data.SQL.MySQL.Stores;
using Birko.Data.SQL.PostgreSQL.Stores;
using Birko.Data.SQL.SqLite.Stores;
using Birko.Data.SQL.View.Migrations;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.SQL.View.Migrations.Tests;

[Table("T898MigItems")]
public class T898MigItem : Birko.Data.Models.AbstractModel
{
    public Guid GroupId { get; set; }
    public decimal Price { get; set; }
}

[Table("T898MigGroups")]
public class T898MigGroup : Birko.Data.Models.AbstractModel
{
    public int Code { get; set; }
}

[View(typeof(T898MigGroup), typeof(T898MigItem), nameof(T898MigGroup.Guid), nameof(T898MigItem.GroupId), name: "T898MigView",
    QueryMode = ViewQueryMode.Persistent)]
public class T898MigAverageView
{
    [ViewField(typeof(T898MigGroup), nameof(T898MigGroup.Code))]
    public int Code { get; set; }

    [AvgField(typeof(T898MigItem), nameof(T898MigItem.Price))]
    public decimal AveragePrice { get; set; }
}

/// <summary>
/// TASK-898 (the user's decision, 2026-12-29) — a persistent view a migration creates averages a decimal as C# does on every
/// provider: <c>ViewSqlGenerator</c> renders through the migration's connector's dialect, and on a server the column is the
/// SUM and the COUNT ("sum|count"), divided in C# decimal by the view reader and ordered by the server's division of the two.
/// Before, a server refused a view's decimal AVG (TASK-892). Without a connector a decimal aggregate is refused by name.
/// </summary>
[Collection("T898Mig")]
public abstract class Task898MigrationViewAverageTestsBase : IDisposable
{
    protected readonly ITestOutputHelper Output;
    protected Task898MigrationViewAverageTestsBase(ITestOutputHelper output) => Output = output;

    protected abstract string Provider { get; }
    protected abstract string? HostVariable { get; }
    protected abstract PasswordSettings Settings();
    protected abstract AbstractConnector Connector(PasswordSettings settings);
    protected virtual char QuoteChar => ViewSqlGenerator.DefaultQuoteChar;

    private const string ViewName = "T898MigView";
    private AbstractConnector? _connector;

    private bool Live()
    {
        if (HostVariable == null || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(HostVariable))) return true;
        var message = $"SKIPPED: set {HostVariable} to run these live tests; set BIRKO_REQUIRE_LIVE to make its absence a failure.";
        Output.WriteLine(message);
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE")))
            throw new InvalidOperationException(message);
        return false;
    }

    private static void Clean(AbstractConnector connector)
    {
        try { connector.DoCommand(c => c.CommandText = "DROP VIEW IF EXISTS " + connector.QuoteIdentifier(ViewName), c => c.ExecuteNonQuery()); } catch { }
        try { connector.DropTable(new[] { typeof(T898MigGroup), typeof(T898MigItem) }); } catch { }
    }

    [Fact]
    public void A_migration_view_averages_a_decimal_as_CSharp_does_and_orders_by_it()
    {
        if (!Live()) return;
        var settings = Settings();
        var connector = Connector(settings);
        _connector = connector;
        Clean(connector);
        connector.CreateTable(new[] { typeof(T898MigGroup), typeof(T898MigItem) });

        // Group 1: a non-terminating division at C#'s 28-digit scale; group 2: a negative average; group 3: a small one.
        var prices = new Dictionary<int, decimal[]>
        {
            [1] = new[] { 1234567890123.456789m, 0.000001m, 1m },
            [2] = new[] { 9.5m, -20.125m },
            [3] = new[] { 0.5m },
        };
        foreach (var (code, values) in prices)
        {
            var group = new T898MigGroup { Guid = Guid.NewGuid(), Code = code };
            connector.Insert(typeof(T898MigGroup), group);
            foreach (var price in values)
                connector.Insert(typeof(T898MigItem), new T898MigItem { Guid = Guid.NewGuid(), GroupId = group.Guid!.Value, Price = price });
        }

        using (var connection = connector.CreateConnection(settings))
        {
            connection.Open();
            using var tx = connection.BeginTransaction();
            new SqlMigrationContext(connection, tx, Provider, connector).CreateView(typeof(T898MigAverageView), quoteChar: QuoteChar);
            tx.Commit();
        }

        var expected = prices.Select(p => (Code: p.Key, Average: p.Value.Average())).OrderByDescending(p => p.Average).ToList();
        var actual = connector.SelectView(typeof(T898MigAverageView), (IEnumerable<Conditions.Condition>?)null,
                new Dictionary<string, bool> { [nameof(T898MigAverageView.AveragePrice)] = true /* descending */ })
            .Cast<T898MigAverageView>()
            .Select(v => (v.Code, Average: v.AveragePrice))
            .ToList();
        Output.WriteLine($"MEASURE {Provider} | {string.Join(", ", actual)} | expected {string.Join(", ", expected)}");

        actual.Should().Equal(expected);
    }

    public void Dispose()
    {
        if (_connector == null) return;
        Clean(_connector);
    }
}

public sealed class Task898MigrationViewWithoutConnectorTests
{
    [Fact]
    public void Without_a_connector_a_decimal_average_is_refused_by_name()
    {
        var act = () => ViewSqlGenerator.GenerateCreateViewSql(typeof(T898MigAverageView));

        act.Should().Throw<NotSupportedException>().WithMessage("*T898MigView*T898MigAverageView.AveragePrice*decimal AVG*TASK-898*");
    }
}

public sealed class SqliteTask898MigrationViewAverageTests : Task898MigrationViewAverageTestsBase
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"birko-t898m-{Guid.NewGuid():N}.db");
    public SqliteTask898MigrationViewAverageTests(ITestOutputHelper output) : base(output) { }
    protected override string Provider => "SQLite";
    protected override string? HostVariable => null;
    protected override PasswordSettings Settings() => new SqLiteSettings(Path.GetDirectoryName(_path)!, Path.GetFileName(_path));
    protected override AbstractConnector Connector(PasswordSettings settings) => new SqLiteConnector((SqLiteSettings)settings);
}

public sealed class PostgreSqlTask898MigrationViewAverageTests : Task898MigrationViewAverageTestsBase
{
    public PostgreSqlTask898MigrationViewAverageTests(ITestOutputHelper output) : base(output) { }
    protected override string Provider => "PostgreSQL";
    protected override string? HostVariable => "BIRKO_PG_HOST";
    protected override PasswordSettings Settings() => new PostgreSqlSettings(Environment.GetEnvironmentVariable("BIRKO_PG_HOST")!,
        LiveDatabase.Name("PG"),
        Environment.GetEnvironmentVariable("BIRKO_PG_USER") ?? "postgres",
        Environment.GetEnvironmentVariable("BIRKO_PG_PASSWORD") ?? "postgres")
    { Port = int.TryParse(Environment.GetEnvironmentVariable("BIRKO_PG_PORT"), out var p) ? p : 5432 };
    protected override AbstractConnector Connector(PasswordSettings settings) => new PostgreSQLConnector((PostgreSqlSettings)settings);
}

public sealed class MySqlTask898MigrationViewAverageTests : Task898MigrationViewAverageTestsBase
{
    public MySqlTask898MigrationViewAverageTests(ITestOutputHelper output) : base(output) { }
    protected override string Provider => "MySQL";
    protected override string? HostVariable => "BIRKO_MYSQL_HOST";
    protected override char QuoteChar => '`';
    protected override PasswordSettings Settings() => new MySqlSettings(Environment.GetEnvironmentVariable("BIRKO_MYSQL_HOST")!,
        LiveDatabase.Name("MYSQL"),
        Environment.GetEnvironmentVariable("BIRKO_MYSQL_USER") ?? "root",
        Environment.GetEnvironmentVariable("BIRKO_MYSQL_PASSWORD") ?? "root")
    { Port = int.TryParse(Environment.GetEnvironmentVariable("BIRKO_MYSQL_PORT"), out var p) ? p : 3306 };
    protected override AbstractConnector Connector(PasswordSettings settings) => new MySQLConnector((MySqlSettings)settings);
}

public sealed class MSSqlTask898MigrationViewAverageTests : Task898MigrationViewAverageTestsBase
{
    public MSSqlTask898MigrationViewAverageTests(ITestOutputHelper output) : base(output) { }
    protected override string Provider => "SQL Server";
    protected override string? HostVariable => "BIRKO_MSSQL_HOST";
    protected override PasswordSettings Settings() => new MSSqlSettings(Environment.GetEnvironmentVariable("BIRKO_MSSQL_HOST")!,
        LiveDatabase.Name("MSSQL"),
        Environment.GetEnvironmentVariable("BIRKO_MSSQL_USER") ?? "sa",
        Environment.GetEnvironmentVariable("BIRKO_MSSQL_PASSWORD") ?? "Birko!Passw0rd",
        int.TryParse(Environment.GetEnvironmentVariable("BIRKO_MSSQL_PORT"), out var p) ? p : 1433)
    { TrustServerCertificate = true };
    protected override AbstractConnector Connector(PasswordSettings settings) => new MSSqlConnector((MSSqlSettings)settings);
}
