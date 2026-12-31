using System;
using System.Collections.Generic;
using System.Data.Common;
using System.IO;
using Birko.Data.Migrations.SQL.Context;
using Birko.Data.Patterns.Schema;
using Birko.Data.SQL;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.SqLite.Stores;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Birko.Data.Migrations.SQL.Tests;

/// <summary>
/// TASK-299: an index declared on a <see cref="FieldDescriptor"/> handed to <c>SqlSchemaBuilder</c> is built with the table,
/// its columns in <see cref="FieldIndex.Order"/> then declaration order, unique when declared so. It used to be accepted and
/// dropped: the table came out with no index.
/// </summary>
public class Task299InlineIndexTests : IDisposable
{
    private readonly string _dir;
    private readonly string _dbPath;

    public Task299InlineIndexTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), $"birko-task299-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_dir);
        _dbPath = Path.Combine(_dir, "indexes.db");
    }

    public void Dispose() => TestTempDirectory.Delete(_dir);

    private AbstractConnector Connector()
        => DataBase.GetConnector<SqLiteConnector>(new SqLiteSettings(_dir, Path.GetFileName(_dbPath)));

    private SqliteConnection Open()
    {
        var conn = new SqliteConnection($"Data Source={_dbPath}");
        conn.Open();
        return conn;
    }

    private static FieldDescriptor Field(string name, params FieldIndex[] indexes)
    {
        var field = new FieldDescriptor { Name = name, Type = FieldType.String, MaxLength = 32 };
        field.Indexes.AddRange(indexes);
        return field;
    }

    private static List<string> IndexColumns(DbConnection conn, string index)
    {
        var columns = new List<string>();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"PRAGMA index_info({index})";
        using var reader = cmd.ExecuteReader();
        while (reader.Read()) columns.Add(reader.GetString(2));
        return columns;
    }

    private static bool IsUnique(DbConnection conn, string table, string index)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT \"unique\" FROM pragma_index_list('{table}') WHERE name = '{index}'";
        return Convert.ToInt64(cmd.ExecuteScalar()) == 1;
    }

    [Fact]
    public void A_declared_index_is_built_with_its_columns_in_declared_order()
    {
        using var conn = Open();
        new SqlSchemaBuilder(conn, null, Connector()).CreateCollection("Rows")
            .WithField("Id", FieldType.Guid, isPrimary: true)
            .WithField(Field("Region", new FieldIndex("ix_rows_code", 2, false, false)))
            .WithField(Field("Code", new FieldIndex("ix_rows_code", 1, false, false)))
            .Build();

        IndexColumns(conn, "ix_rows_code").Should().Equal("Code", "Region");
        IsUnique(conn, "Rows", "ix_rows_code").Should().BeFalse();
    }

    [Fact]
    public void A_unique_declaration_builds_a_unique_index()
    {
        using var conn = Open();
        new SqlSchemaBuilder(conn, null, Connector()).CreateCollection("Rows")
            .WithField("Id", FieldType.Guid, isPrimary: true)
            .WithField(Field("Code", new FieldIndex("ux_rows_code", 0, false, true)))
            .Build();

        IsUnique(conn, "Rows", "ux_rows_code").Should().BeTrue();
    }

    [Fact]
    public void One_index_declared_unique_by_some_members_only_is_refused_by_name()
    {
        using var conn = Open();
        var act = () => new SqlSchemaBuilder(conn, null, Connector()).CreateCollection("Rows")
            .WithField(Field("A", new FieldIndex("ix_mixed", 0, false, true)))
            .WithField(Field("B", new FieldIndex("ix_mixed", 1, false, false)))
            .Build();

        act.Should().Throw<InvalidOperationException>().Which.Message.Should().Contain("ix_mixed");
    }

    [Fact]
    public void Equal_orders_keep_declaration_order()
    {
        using var conn = Open();
        new SqlSchemaBuilder(conn, null, Connector()).CreateCollection("Rows")
            .WithField(Field("B", new FieldIndex("ix_tie", 0, false, false)))
            .WithField(Field("A", new FieldIndex("ix_tie", 0, false, false)))
            .Build();

        IndexColumns(conn, "ix_tie").Should().Equal("B", "A");
    }
}
