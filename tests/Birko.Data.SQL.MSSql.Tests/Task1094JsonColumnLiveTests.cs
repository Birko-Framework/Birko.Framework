using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Birko.Data.Models;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.MSSql.Stores;
using Microsoft.Data.SqlClient;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.SQL.MSSql.Tests;

/// <summary>
/// TASK-1094 on MSSql: a <c>[JsonField]</c> property is a JSON column (the user's decisions) — a string stored as given,
/// a class serialized and read back — through an insert and the bulk path.
/// </summary>
/// <remarks>Gated on the provider's host variable; set <c>BIRKO_REQUIRE_LIVE</c> so a missing server fails.</remarks>
public class Task1094JsonColumnLiveTests
{
    private static string? Host => Environment.GetEnvironmentVariable("BIRKO_MSSQL_HOST");
    private static int Port => int.TryParse(Environment.GetEnvironmentVariable("BIRKO_MSSQL_PORT"), out var p) ? p : 1433;
    private static string User => Environment.GetEnvironmentVariable("BIRKO_MSSQL_USER") ?? "sa";
    private static string Password => Environment.GetEnvironmentVariable("BIRKO_MSSQL_PASSWORD") ?? "Birko!Passw0rd";
    private static string Database => LiveDatabase.Dedicated("MSSQL", "task1094jsoncolumn");
    private const string Label = "SQL Server";
    private const string HostVar = "BIRKO_MSSQL_HOST";
    private static MSSqlSettings Settings() => new(Host!, Database, User, Password, Port) { TrustServerCertificate = true };
    private static MSSqlConnector Connector() => new(Settings());
    private static object? Scalar(string sql)
    {
        using var connection = new SqlConnection(Settings().GetConnectionString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }
    private static void Drop() => Scalar("DROP TABLE IF EXISTS [Json1094]");
    private static string ColumnType(string column) =>
        (string)Scalar($"SELECT DATA_TYPE + '(' + CAST(CHARACTER_MAXIMUM_LENGTH AS varchar(10)) + ')' FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Json1094' AND COLUMN_NAME = '{column}'")!;
    private static bool RequireLive => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE"));
    private readonly ITestOutputHelper _output;

    public Task1094JsonColumnLiveTests(ITestOutputHelper output) => _output = output;

    private bool RequireServer()
    {
        if (!string.IsNullOrWhiteSpace(Host)) return true;
        var message = $"SKIPPED: no live {Label}. Set {HostVar} to exercise this test; set BIRKO_REQUIRE_LIVE to make its absence a failure.";
        _output.WriteLine(message);
        if (RequireLive) throw new InvalidOperationException(message);
        return false;
    }

    [Table("Json1094")]
    public class Doc : AbstractModel
    {
        [JsonField] public string? Raw { get; set; }
        [JsonField] public Payload? Data { get; set; }
    }

    public class Payload
    {
        public string? Name { get; set; }
        public int Count { get; set; }
        public List<string> Tags { get; set; } = new();
    }

    private static Doc Sample(string name) => new()
    {
        Guid = Guid.NewGuid(),
        Raw = "{\"a\": 1, \"b\": [true, null]}",
        Data = new Payload { Name = name, Count = 3, Tags = { "x", "y" } }
    };

    private static void ShouldRoundTrip(Doc written, Doc? read)
    {
        read.Should().NotBeNull();
        JsonDocument.Parse(read!.Raw!).RootElement.GetProperty("a").GetInt32().Should().Be(1, "the text is stored as JSON");
        read.Data.Should().BeEquivalentTo(written.Data);
    }

    [Fact]
    public void The_column_is_the_decided_json_type_and_a_value_round_trips()
    {
        if (!RequireServer()) return;
        Drop();
        var connector = Connector();
        connector.CreateTable(new[] { typeof(Doc) });
        var written = Sample("one");

        connector.Insert(written);
        var read = connector.Select(typeof(Doc), (System.Linq.Expressions.Expression<Func<Doc, bool>>)(d => d.Guid == written.Guid)).Cast<Doc>().SingleOrDefault();

        ColumnType("Data").Should().Be("nvarchar(-1)");
        ShouldRoundTrip(written, read);
    }

    [Fact]
    public void A_null_document_round_trips_as_null()
    {
        if (!RequireServer()) return;
        Drop();
        var connector = Connector();
        connector.CreateTable(new[] { typeof(Doc) });
        var written = new Doc { Guid = Guid.NewGuid() };

        connector.Insert(written);
        var read = connector.Select(typeof(Doc), (System.Linq.Expressions.Expression<Func<Doc, bool>>)(d => d.Guid == written.Guid)).Cast<Doc>().Single();

        read.Raw.Should().BeNull();
        read.Data.Should().BeNull();
    }

    /// <summary>The user's decision: the column carries the ISJSON check, so the server itself refuses invalid JSON written
    /// around the framework (the framework refuses it before the server, on every provider).</summary>
    [Fact]
    public void The_column_check_refuses_invalid_json()
    {
        if (!RequireServer()) return;
        Drop();
        Connector().CreateTable(new[] { typeof(Doc) });

        FluentActions.Invoking(() => Scalar("INSERT INTO [Json1094] (Guid, Raw) VALUES (NEWID(), N'{not json')"))
            .Should().Throw<SqlException>().Where(e => e.Message.Contains("CHECK"));
    }

    /// <summary>A [JsonField] column can be dropped: its unnamed ISJSON check is dropped first (Msg 5074 otherwise).</summary>
    [Fact]
    public void A_json_column_can_be_dropped()
    {
        if (!RequireServer()) return;
        Drop();
        var connector = Connector();
        connector.CreateTable(new[] { typeof(Doc) });
        // As a migration drops it (SqlSchemaBuilder.DropField): a plain string field named like the former JSON column.
        var raw = Birko.Data.SQL.Fields.AbstractField.CreateAbstractField(typeof(Doc).GetProperty(nameof(Doc.Raw))!)!;

        connector.AlterTableDrop("Json1094", new[] { raw });

        Scalar("SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Json1094' AND COLUMN_NAME = 'Raw'").Should().Be(0);
    }

    /// <summary>The native bulk path (PostgreSQL's binary COPY, SQL Server's SqlBulkCopy) writes the document too.</summary>
    [Fact]
    public void The_bulk_path_writes_the_document()
    {
        if (!RequireServer()) return;
        Drop();
        var connector = Connector();
        connector.CreateTable(new[] { typeof(Doc) });
        var written = new[] { Sample("bulk-1"), Sample("bulk-2") };

        connector.BulkInsert(typeof(Doc), written);
        var read = connector.Select(typeof(Doc), (System.Linq.Expressions.Expression<Func<Doc, bool>>)(d => true)).Cast<Doc>().ToList();

        read.Should().HaveCount(2);
        foreach (var w in written) ShouldRoundTrip(w, read.Single(r => r.Guid == w.Guid));
    }
}
