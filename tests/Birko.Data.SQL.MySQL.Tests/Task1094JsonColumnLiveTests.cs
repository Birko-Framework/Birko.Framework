using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Birko.Data.Models;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.MySQL.Stores;
using MySqlConnector;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.SQL.MySQL.Tests;

/// <summary>
/// TASK-1094 on MySQL: a <c>[JsonField]</c> property is a JSON column (the user's decisions) — a string stored as given,
/// a class serialized and read back — through an insert and the bulk path.
/// </summary>
/// <remarks>Gated on the provider's host variable; set <c>BIRKO_REQUIRE_LIVE</c> so a missing server fails.</remarks>
public class Task1094JsonColumnLiveTests
{
    private static string? Host => Environment.GetEnvironmentVariable("BIRKO_MYSQL_HOST");
    private static int Port => int.TryParse(Environment.GetEnvironmentVariable("BIRKO_MYSQL_PORT"), out var p) ? p : 3306;
    private static string User => Environment.GetEnvironmentVariable("BIRKO_MYSQL_USER") ?? "root";
    private static string Password => Environment.GetEnvironmentVariable("BIRKO_MYSQL_PASSWORD") ?? "root";
    private static string Database => LiveDatabase.Dedicated("MYSQL", "task1094jsoncolumn");
    private const string Label = "MySQL";
    private const string HostVar = "BIRKO_MYSQL_HOST";
    private static MySqlSettings Settings() => new(Host!, Database, User, Password, Port);
    private static MySQLConnector Connector() => new(Settings());
    private static object? Scalar(string sql)
    {
        using var connection = new MySqlConnection(Settings().GetConnectionString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }
    private static void Drop() => Scalar("DROP TABLE IF EXISTS `Json1094`");
    private static string ColumnType(string column) =>
        Convert.ToString(Scalar($"SELECT DATA_TYPE FROM information_schema.columns WHERE table_schema = DATABASE() AND table_name = 'Json1094' AND column_name = '{column}'"))!;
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

        ColumnType("Data").Should().Be("json");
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

    /// <summary>The native bulk path writes the document too (TASK-1094's merge gate: MySQL's multi-row insert bound the
    /// marker directly, which MySqlConnector refused).</summary>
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
