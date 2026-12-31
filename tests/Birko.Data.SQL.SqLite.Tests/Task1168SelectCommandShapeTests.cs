using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Birko.Data.Models;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.SqLite.Stores;
using Birko.Data.Stores;
using FluentAssertions;
using Xunit;

namespace Birko.Data.SQL.SqLite.Tests;

/// <summary>
/// TASK-1168 (SH-L138, the user's decision): no public member renders a caller's ORDER BY key as SQL. The overloads that
/// took names, fields and keys as text are protected; the public one takes <see cref="OrderBy{T}"/> and resolves each
/// property against the table. TASK-189 measured the hole: a key "Name; DROP TABLE P189Rows --" was written into the SQL.
/// </summary>
public class Task1168SelectCommandShapeTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"birko-t1168-{Guid.NewGuid():N}");
    public void Dispose() => TestTempDirectory.Delete(_root);

    [Table("T1168Rows")]
    public class Row : AbstractModel { public string? Name { get; set; } }

    private SqLiteConnector Connector()
    {
        var connector = (SqLiteConnector)new SqLiteSqlStoreFactory(new SqLiteSettings(_root, "t.db")).GetConnector();
        connector.CreateTable(new[] { typeof(Row) });
        return connector;
    }

    [Fact]
    public void An_injected_sort_key_is_refused()
    {
        var connector = Connector();
        using var connection = connector.CreateConnection(connector.Settings);
        using var command = connection.CreateCommand();

        var act = () => connector.CreateSelectCommand(command, null, OrderBy<Row>.ByName("Name; DROP TABLE T1168Rows --"));

        act.Should().Throw<Exception>();
        command.CommandText.Should().NotContain("DROP");
    }

    [Fact]
    public void A_property_sort_renders_resolved()
    {
        var connector = Connector();
        using var connection = connector.CreateConnection(connector.Settings);
        using var command = connection.CreateCommand();

        connector.CreateSelectCommand(command, null, OrderBy<Row>.ByDescending(r => r.Name));

        command.CommandText.Should().Contain("ORDER BY").And.Contain("DESC").And.Contain("T1168Rows");
    }

    [Fact]
    public void No_public_member_takes_raw_sort_keys()
    {
        var raw = typeof(AbstractConnector).GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(m => m.Name is "CreateSelectCommand" or "Select" or "SelectAsync")
            .Where(m => m.GetParameters().Any(p => p.ParameterType == typeof(IEnumerable<string>)))
            .Select(m => m.ToString())
            .ToList();
        raw.Should().BeEmpty("a public member over table names renders caller text");
    }
}
