using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Birko.Data.Models;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.PostgreSQL.Stores;
using Npgsql;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.SQL.PostgreSQL.Tests;

/// <summary>
/// TASK-1094 on PostgreSQL: a <c>[JsonField]</c> property is a JSON column (the user's decisions) — a string stored as given,
/// a class serialized and read back — through an insert and the bulk path.
/// </summary>
/// <remarks>Gated on the provider's host variable; set <c>BIRKO_REQUIRE_LIVE</c> so a missing server fails.</remarks>
public class Task1094JsonColumnLiveTests
{
    private static string? Host => Environment.GetEnvironmentVariable("BIRKO_PG_HOST");
    private static int Port => int.TryParse(Environment.GetEnvironmentVariable("BIRKO_PG_PORT"), out var p) ? p : 5432;
    private static string User => Environment.GetEnvironmentVariable("BIRKO_PG_USER") ?? "postgres";
    private static string Password => Environment.GetEnvironmentVariable("BIRKO_PG_PASSWORD") ?? "postgres";
    private static string Database => LiveDatabase.Dedicated("PG", "task1094jsoncolumn");
    private const string Label = "PostgreSQL";
    private const string HostVar = "BIRKO_PG_HOST";
    private static PostgreSqlSettings Settings() => new(Host!, Database, User, Password) { Port = Port };
    private static PostgreSQLConnector Connector() => new(Settings());
    private static object? Scalar(string sql)
    {
        using var connection = new NpgsqlConnection(Settings().GetConnectionString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }
    private static void Drop() => Scalar("DROP TABLE IF EXISTS \"Json1094\"");
    private static string ColumnType(string column) =>
        (string)Scalar($"SELECT data_type FROM information_schema.columns WHERE table_name = 'Json1094' AND column_name = '{column.ToLowerInvariant()}'")!;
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

        ColumnType("Data").Should().Be("jsonb");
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

    /// <summary>The value is bound as jsonb (Npgsql requires it), so the server can read inside it.</summary>
    [Fact]
    public void The_server_reads_inside_the_document()
    {
        if (!RequireServer()) return;
        Drop();
        var connector = Connector();
        connector.CreateTable(new[] { typeof(Doc) });
        connector.Insert(Sample("inside"));

        Scalar("SELECT data->>'name' FROM \"Json1094\"").Should().Be("inside");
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

    // ── TASK-1095 ──

    [Table("Json1095Dom")]
    public class DomDoc : AbstractModel
    {
        [JsonField] public System.Text.Json.Nodes.JsonObject? Node { get; set; }
        [JsonField] public System.Text.Json.JsonElement Element { get; set; }
    }

    /// <summary>TASK-1095: the JSON DOM types are jsonb columns and round-trip; an unset JsonElement is stored as null.</summary>
    [Fact]
    public void The_json_dom_types_are_jsonb_and_round_trip()
    {
        if (!RequireServer()) return;
        Scalar("DROP TABLE IF EXISTS \"Json1095Dom\"");
        var connector = Connector();
        connector.CreateTable(new[] { typeof(DomDoc) });
        var full = new DomDoc
        {
            Guid = Guid.NewGuid(),
            Node = new System.Text.Json.Nodes.JsonObject { ["a"] = 1 },
            Element = System.Text.Json.JsonDocument.Parse("[1,2]").RootElement,
        };
        var empty = new DomDoc { Guid = Guid.NewGuid() };

        connector.Insert(full);
        connector.Insert(empty);
        var read = connector.Select(typeof(DomDoc), (System.Linq.Expressions.Expression<Func<DomDoc, bool>>)(d => true)).Cast<DomDoc>().ToList();

        Scalar("SELECT data_type FROM information_schema.columns WHERE table_name = 'Json1095Dom' AND column_name = 'node'").Should().Be("jsonb");
        read.Single(d => d.Guid == full.Guid).Node!["a"]!.GetValue<int>().Should().Be(1);
        read.Single(d => d.Guid == full.Guid).Element.GetArrayLength().Should().Be(2);
        read.Single(d => d.Guid == empty.Guid).Element.ValueKind.Should().Be(System.Text.Json.JsonValueKind.Undefined);
        Scalar("DROP TABLE IF EXISTS \"Json1095Dom\"");
    }

    /// <summary>TASK-1095: a text filter on a jsonb column is refused before PostgreSQL answers "operator does not exist:
    /// jsonb ~~ text"; a null check runs.</summary>
    [Fact]
    public void A_text_filter_on_a_jsonb_column_is_refused_and_a_null_check_runs()
    {
        if (!RequireServer()) return;
        Drop();
        var connector = Connector();
        connector.CreateTable(new[] { typeof(Doc) });
        connector.Insert(Sample("n"));

        FluentActions.Invoking(() => connector.Select(typeof(Doc), (System.Linq.Expressions.Expression<Func<Doc, bool>>)(d => d.Raw!.Contains("a"))).Cast<Doc>().ToList())
            .Should().Throw<NotSupportedException>().WithMessage("*[JsonField]*");
        connector.Select(typeof(Doc), (System.Linq.Expressions.Expression<Func<Doc, bool>>)(d => d.Raw != null)).Cast<Doc>().Should().HaveCount(1);
    }
}
