using System;
using System.Data.Common;
using Birko.Data.Migrations.SQL.Context;
using Birko.Data.Patterns.Schema;
using Birko.Data.SQL;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.MSSql.Stores;
using Birko.Data.SQL.MySQL.Stores;
using FluentAssertions;
using Microsoft.Data.SqlClient;
using MySqlConnector;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.Migrations.SQL.Tests;

/// <summary>
/// TASK-299, the case TASK-264 could not cover: a string field declared with NO length and an inline index. Its column is
/// marked as an index key before the DDL, so SQL Server and MySQL bound it and the index builds. Unmarked it is NVARCHAR(MAX)
/// (Msg 1919) or LONGTEXT (ERROR 1170), and the migration fails. Gated on BIRKO_MSSQL_HOST / BIRKO_MYSQL_HOST.
/// </summary>
public abstract class Task299InlineIndexLiveTestsBase
{
    private readonly ITestOutputHelper _output;
    protected Task299InlineIndexLiveTestsBase(ITestOutputHelper output) => _output = output;

    protected abstract string? HostVariable { get; }
    protected abstract AbstractConnector Connector();
    protected abstract DbConnection OpenRaw();
    protected abstract void DropIfExists(DbConnection connection, string table);
    protected abstract bool IndexExists(DbConnection connection, string table, string index);
    protected virtual void Bootstrap() { }

    private bool RequireServer()
    {
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(HostVariable!))) return true;
        var message = $"SKIPPED: set {HostVariable} to exercise this test; set BIRKO_REQUIRE_LIVE to make its absence a failure.";
        _output.WriteLine(message);
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE")))
            throw new InvalidOperationException(message);
        return false;
    }

    [Fact]
    public void An_unlengthed_string_with_an_inline_index_is_bounded_and_the_index_builds()
    {
        if (!RequireServer()) return;
        Bootstrap();
        const string table = "T299Inline";
        using var conn = OpenRaw();
        DropIfExists(conn, table);
        try
        {
            var code = new FieldDescriptor { Name = "Code", Type = FieldType.String };
            code.Indexes.Add(new FieldIndex("ix_t299_code", 0, false, false));

            new SqlSchemaBuilder(conn, null, Connector()).CreateCollection(table)
                .WithField("Id", FieldType.Guid, isPrimary: true)
                .WithField(code)
                .Build();

            IndexExists(conn, table, "ix_t299_code").Should().BeTrue();
        }
        finally
        {
            DropIfExists(conn, table);
        }
    }
}

public class MsSqlTask299InlineIndexLiveTests : Task299InlineIndexLiveTestsBase
{
    public MsSqlTask299InlineIndexLiveTests(ITestOutputHelper output) : base(output) { }

    protected override string? HostVariable => "BIRKO_MSSQL_HOST";
    private static string? Host => Environment.GetEnvironmentVariable("BIRKO_MSSQL_HOST");
    private static int Port => int.TryParse(Environment.GetEnvironmentVariable("BIRKO_MSSQL_PORT"), out var p) ? p : 1433;
    private static string User => Environment.GetEnvironmentVariable("BIRKO_MSSQL_USER") ?? "sa";
    private static string Password => Environment.GetEnvironmentVariable("BIRKO_MSSQL_PASSWORD") ?? "Birko!Passw0rd";
    private static string Database => LiveDatabase.Name("MSSQL");
    private static MSSqlSettings Settings() => new(Host!, Database, User, Password, Port) { TrustServerCertificate = true };

    protected override AbstractConnector Connector() => DataBase.GetConnector<MSSqlConnector>(Settings());

    protected override void Bootstrap()
    {
        var master = new MSSqlSettings(Host!, "master", User, Password, Port) { TrustServerCertificate = true };
        using var connection = new SqlConnection(master.GetConnectionString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "IF DB_ID(@d) IS NULL BEGIN DECLARE @sql nvarchar(max) = N'CREATE DATABASE ' + QUOTENAME(@d); EXEC sp_executesql @sql; END";
        command.Parameters.AddWithValue("@d", Database);
        command.ExecuteNonQuery();
    }

    protected override DbConnection OpenRaw()
    {
        var connection = new SqlConnection(Settings().GetConnectionString());
        connection.Open();
        return connection;
    }

    protected override void DropIfExists(DbConnection connection, string table)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"DROP TABLE IF EXISTS [{table}]";
        command.ExecuteNonQuery();
    }

    protected override bool IndexExists(DbConnection connection, string table, string index)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM sys.indexes WHERE name = @i AND object_id = OBJECT_ID(@t)";
        command.Parameters.Add(new SqlParameter("@i", index));
        command.Parameters.Add(new SqlParameter("@t", table));
        return Convert.ToInt32(command.ExecuteScalar()) == 1;
    }
}

public class MySqlTask299InlineIndexLiveTests : Task299InlineIndexLiveTestsBase
{
    public MySqlTask299InlineIndexLiveTests(ITestOutputHelper output) : base(output) { }

    protected override string? HostVariable => "BIRKO_MYSQL_HOST";
    private static string? Host => Environment.GetEnvironmentVariable("BIRKO_MYSQL_HOST");
    private static int Port => int.TryParse(Environment.GetEnvironmentVariable("BIRKO_MYSQL_PORT"), out var p) ? p : 3306;
    private static string User => Environment.GetEnvironmentVariable("BIRKO_MYSQL_USER") ?? "root";
    private static string Password => Environment.GetEnvironmentVariable("BIRKO_MYSQL_PASSWORD") ?? "root";
    private static string Database => LiveDatabase.Name("MYSQL");
    private static MySqlSettings Settings() => new(Host!, Database, User, Password) { Port = Port };

    protected override AbstractConnector Connector() => DataBase.GetConnector<MySQLConnector>(Settings());

    protected override DbConnection OpenRaw()
    {
        var connection = new MySqlConnection(Settings().GetConnectionString());
        connection.Open();
        return connection;
    }

    protected override void DropIfExists(DbConnection connection, string table)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"DROP TABLE IF EXISTS `{table}`";
        command.ExecuteNonQuery();
    }

    protected override bool IndexExists(DbConnection connection, string table, string index)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM information_schema.statistics WHERE table_schema = DATABASE() AND table_name = @t AND index_name = @i";
        command.Parameters.Add(new MySqlParameter("@t", table));
        command.Parameters.Add(new MySqlParameter("@i", index));
        return Convert.ToInt32(command.ExecuteScalar()) >= 1;
    }
}
