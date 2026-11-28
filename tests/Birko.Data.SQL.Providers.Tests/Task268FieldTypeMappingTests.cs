using System;
using System.Linq;
using Birko.Data.Models;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.Fields;
using Birko.Data.SQL.MSSql.Stores;
using Birko.Data.SQL.MySQL.Stores;
using Birko.Data.SQL.PostgreSQL.Stores;
using Birko.Data.SQL.SqLite.Stores;
using FluentAssertions;
using Xunit;

namespace Birko.Data.SQL.Providers.Tests;

/// <summary>
/// TASK-268 — a <c>TimeOnly</c> column is declared as a bounded 8-character text on the server providers (its stored
/// shape, <c>HH:mm:ss</c>, is fixed-width), so it can be indexed and its ordering holds by construction; SQLite keeps
/// <c>TEXT</c> (its type affinity, pinned). And a <see cref="CharField"/> cannot be built with no length, which rendered
/// <c>NVARCHAR()</c> / <c>VARCHAR()</c>, a syntax error. Ordering against a live server is
/// <c>TimeOnlyOrderContract</c>.
/// </summary>
public class Task268FieldTypeMappingTests
{
    [Table("T268Rows")]
    public class Row : AbstractModel
    {
        public TimeOnly At { get; set; }
        public TimeOnly? Until { get; set; }
    }

    private static AbstractField Field(string name)
        => Birko.Data.SQL.DataBase.LoadTable(typeof(Row)).Fields.Values.Single(f => f.Property?.Name == name);

    public static TheoryData<string, string> Declared => new()
    {
        { "MSSql", "NVARCHAR(8)" },
        { "MySQL", "VARCHAR(8)" },
        { "PostgreSQL", "VARCHAR(8)" },
        { "SQLite", "TEXT" },
    };

    private static AbstractConnectorBase Connector(string provider) => provider switch
    {
        "MSSql" => new MSSqlConnector(new MSSqlSettings("t268.example.net", "db", "user", "pw", 1433, true)),
        "MySQL" => new MySQLConnector(new MySqlSettings("t268.example.net", "db", "user", "pw")),
        "PostgreSQL" => new PostgreSQLConnector(new PostgreSqlSettings("t268.example.net", "db", "user", "pw")),
        _ => new SqLiteConnector(new SqLiteSettings(System.IO.Path.GetTempPath(), "t268-unused.db")),
    };

    [Theory]
    [MemberData(nameof(Declared))]
    public void A_TimeOnly_column_is_declared_as_bounded_text(string provider, string expected)
    {
        var connector = Connector(provider);
        foreach (var name in new[] { nameof(Row.At), nameof(Row.Until) })
        {
            var field = Field(name);
            connector.ConvertType(field.Type, field).Should().Be(expected, $"{provider} {name}");
        }
    }

    [Fact]
    public void A_TimeOnly_field_declares_its_fixed_width()
        => Field(nameof(Row.At)).TextLength.Should().Be(8, "HH:mm:ss");

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(-1)]
    public void A_CharField_without_a_positive_length_cannot_be_built(int? length)
    {
        var property = typeof(Row).GetProperty(nameof(Row.Guid))!;
        var act = () => new CharField(property, "Name", lenght: length);
        act.Should().Throw<ArgumentOutOfRangeException>().WithMessage("*length*");
    }
}
