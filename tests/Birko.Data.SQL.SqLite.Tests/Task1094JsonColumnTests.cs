using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Birko.Data.Models;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.Fields;
using Birko.Data.SQL.SqLite.Stores;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Birko.Data.SQL.SqLite.Tests;

/// <summary>TASK-1094 on SQLite: a <c>[JsonField]</c> is a TEXT column (SQLite has no JSON type) holding the JSON text,
/// a string as given and a class serialized, through an insert and the bulk path.</summary>
public class Task1094JsonColumnTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "t1094-" + Guid.NewGuid().ToString("N"));

    public Task1094JsonColumnTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        SqlitePool.ClearForDirectory(_dir, 2);
        try { Directory.Delete(_dir, true); } catch (IOException) { }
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

    private SqLiteConnector Connector() => new(new SqLiteSettings(_dir, "json.db"));

    private static Doc Sample(string name) => new()
    {
        Guid = Guid.NewGuid(),
        Raw = "{\"a\": 1}",
        Data = new Payload { Name = name, Count = 3, Tags = { "x", "y" } }
    };

    [Fact]
    public void The_column_is_text_and_a_value_round_trips()
    {
        var connector = Connector();
        connector.CreateTable(new[] { typeof(Doc) });
        var written = Sample("one");

        connector.Insert(written);
        var read = connector.Select(typeof(Doc), (System.Linq.Expressions.Expression<Func<Doc, bool>>)(d => d.Guid == written.Guid)).Cast<Doc>().Single();

        read.Raw.Should().Be("{\"a\": 1}");
        read.Data.Should().BeEquivalentTo(written.Data);
        using var connection = new SqliteConnection(new SqLiteSettings(_dir, "json.db").GetConnectionString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT type FROM pragma_table_info('Json1094') WHERE name = 'Data'";
        command.ExecuteScalar().Should().Be("TEXT");
        command.CommandText = "SELECT json_extract(Data, '$.name') FROM Json1094";
        command.ExecuteScalar().Should().Be("one", "the class is stored as camelCase JSON text");
    }

    [Fact]
    public void The_bulk_path_writes_the_document()
    {
        var connector = Connector();
        connector.CreateTable(new[] { typeof(Doc) });
        var written = new[] { Sample("b1"), Sample("b2") };

        connector.BulkInsert(typeof(Doc), written);
        var read = connector.Select(typeof(Doc), (System.Linq.Expressions.Expression<Func<Doc, bool>>)(d => true)).Cast<Doc>().ToList();

        read.Select(r => r.Data!.Name).Should().BeEquivalentTo("b1", "b2");
    }

    /// <summary>The declaration: a [JsonField] is a JsonColumnField whatever the property's type; a key cannot be one.</summary>
    [Fact]
    public void JsonField_declares_a_json_column_and_refuses_a_key()
    {
        var field = AbstractField.CreateAbstractField(typeof(Doc).GetProperty(nameof(Doc.Data))!, new Field[] { new JsonField() });
        field.Should().BeOfType<JsonColumnField>();
        field!.IsNotNull.Should().BeFalse();

        FluentActions.Invoking(() => AbstractField.CreateAbstractField(typeof(Doc).GetProperty(nameof(Doc.Raw))!,
                new Field[] { new JsonField(), new PrimaryField() }))
            .Should().Throw<Exception>().WithMessage("*cannot be a primary*");
    }

    // ── TASK-1094's merge gate ──

    public class ScalarDoc : AbstractModel { [JsonField] public decimal Score { get; set; } }
    [Table("JsonUnique")]
    public class UniqueDoc : AbstractModel { [JsonField, UniqueField] public string? Raw { get; set; } }
    [Table("JsonIndexed")]
    public class IndexedDoc : AbstractModel { [JsonField, IndexedField("ix_raw")] public string? Raw { get; set; } }
    [Table("JsonComposite"), CompositeIndex("ix_both", nameof(Raw), nameof(Name))]
    public class CompositeDoc : AbstractModel { [JsonField] public string? Raw { get; set; } public string? Name { get; set; } }
    [Table("JsonObject")]
    public class ObjectDoc : AbstractModel { [JsonField] public object? Data { get; set; } }

    /// <summary>The user's decision: a [JsonField] holds an object or array, so a type that serializes to a scalar is
    /// refused at mapping, on every provider.</summary>
    [Fact]
    public void A_scalar_typed_json_field_is_refused()
    {
        foreach (var type in new[] { typeof(byte[]), typeof(Uri), typeof(Half), typeof(int?) })
            JsonColumnField.IsScalarType(type).Should().BeTrue(type.Name);
        foreach (var type in new[] { typeof(List<string>), typeof(Payload), typeof(Dictionary<string, int>), typeof(object), typeof(string) })
            JsonColumnField.IsScalarType(type).Should().BeFalse(type.Name);

        FluentActions.Invoking(() => AbstractField.CreateAbstractField(typeof(ScalarDoc).GetProperty(nameof(ScalarDoc.Score))!,
                new Field[] { new JsonField() }))
            .Should().Throw<Exception>().WithMessage("*object or array*");
    }

    /// <summary>Rule 41: what a JSON column cannot express — unique, an index key — is refused, not dropped.</summary>
    [Fact]
    public void Unique_and_index_declarations_on_a_json_field_are_refused()
    {
        FluentActions.Invoking(() => AbstractField.CreateAbstractField(typeof(UniqueDoc).GetProperty(nameof(UniqueDoc.Raw))!,
                new Field[] { new JsonField(), new UniqueField() }))
            .Should().Throw<Exception>().WithMessage("*cannot also be unique*");
        var connector = Connector();
        connector.Invoking(c => c.CreateTable(new[] { typeof(IndexedDoc) })).Should().Throw<Exception>();
        connector.Invoking(c => c.CreateTable(new[] { typeof(CompositeDoc) })).Should().Throw<Exception>().WithMessage("*[JsonField]*");
    }

    /// <summary>Text that is not a JSON object or array is refused before the database, on every provider — so the bulk
    /// paths, which skip SQL Server's check constraint, cannot store it either.</summary>
    [Fact]
    public void Invalid_or_scalar_text_is_refused_at_write()
    {
        var connector = Connector();
        connector.CreateTable(new[] { typeof(Doc) });
        var bad = Sample("bad");
        bad.Raw = "{not json";
        connector.Invoking(c => c.Insert(bad)).Should().Throw<ArgumentException>();
        bad.Raw = "42";
        connector.Invoking(c => c.BulkInsert(typeof(Doc), new[] { bad })).Should().Throw<ArgumentException>().WithMessage("*object or array*");
    }

    /// <summary>A string held by an `object` property is serialized like any value, not stored as raw text.</summary>
    [Fact]
    public void An_object_property_holding_a_list_is_serialized()
    {
        var connector = Connector();
        connector.CreateTable(new[] { typeof(ObjectDoc) });
        var doc = new ObjectDoc { Guid = Guid.NewGuid(), Data = new[] { "hello" } };

        connector.Insert(doc);
        var read = connector.Select(typeof(ObjectDoc), (System.Linq.Expressions.Expression<Func<ObjectDoc, bool>>)(d => true)).Cast<ObjectDoc>().Single();

        read.Data.Should().BeOfType<JsonElement>().Which.ValueKind.Should().Be(JsonValueKind.Array);
    }

    /// <summary>A filter cannot compare a JSON document by value (each provider compares it differently); a null check can.</summary>
    [Fact]
    public void A_filter_cannot_compare_a_json_column_but_can_test_null()
    {
        var connector = Connector();
        connector.CreateTable(new[] { typeof(Doc) });
        connector.Insert(new Doc { Guid = Guid.NewGuid() });

        connector.Invoking(c => c.Select(typeof(Doc), (System.Linq.Expressions.Expression<Func<Doc, bool>>)(d => d.Raw == "{}")).Cast<Doc>().ToList())
            .Should().Throw<NotSupportedException>().WithMessage("*[JsonField]*");
        connector.Select(typeof(Doc), (System.Linq.Expressions.Expression<Func<Doc, bool>>)(d => d.Raw == null)).Cast<Doc>().Should().HaveCount(1);
    }

    /// <summary>A rule-based filter refuses a value comparison on a [JsonField] too, as the lambda path does.</summary>
    [Fact]
    public void A_rule_cannot_compare_a_json_column()
    {
        var connector = Connector();
        connector.CreateTable(new[] { typeof(Doc) });
        var rule = new Birko.Rules.Rule("Raw", Birko.Rules.ComparisonOperator.Equal, "{}");

        FluentActions.Invoking(() => connector.Select(typeof(Doc), Birko.Data.SQL.Conditions.RuleConditionConverter.ToConditions<Doc>(rule)).Cast<Doc>().ToList())
            .Should().Throw<NotSupportedException>().WithMessage("*[JsonField]*");
    }
}
