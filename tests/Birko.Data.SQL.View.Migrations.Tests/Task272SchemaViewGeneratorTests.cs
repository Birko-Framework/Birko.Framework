using System;
using Birko.Data.Models;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.View.Migrations;
using FluentAssertions;
using Xunit;

namespace Birko.Data.SQL.View.Migrations.Tests;

[Table("T272GenEvts", Schema = "t272gen")]
public class T272GenEvt : AbstractModel
{
    public string? Name { get; set; }
}

[Table("T272GenPlain")]
public class T272GenPlain : AbstractModel
{
    public string? Name { get; set; }
}

[View(typeof(T272GenEvt), typeof(T272GenPlain), nameof(T272GenEvt.Name), nameof(T272GenPlain.Name))]
public class T272GenView
{
    [ViewField(typeof(T272GenPlain), nameof(T272GenPlain.Name))]
    public string? Name { get; set; }
}

/// <summary>
/// TASK-272: <c>ViewSqlGenerator</c> does not render a table's schema (a qualifier on PostgreSQL and SQL Server, a
/// <c>schema__</c> prefix on MySQL and SQLite), with or without a connector. It refuses such a view instead of writing it
/// against the default schema. TASK-1129: the message says why as things are now; it said the generator had no connector,
/// which a migration's <c>CreateView</c> always passes.
/// </summary>
public class Task272SchemaViewGeneratorTests
{
    [Fact]
    public void A_view_over_a_table_in_a_schema_is_refused()
    {
        FluentActions.Invoking(() => ViewSqlGenerator.GenerateCreateViewSql(typeof(T272GenView), "t272_gen_view"))
            .Should().Throw<NotSupportedException>().WithMessage("*T272GenEvts*CreateView*");
    }

    [Fact]
    public void With_a_connector_the_refusal_says_the_schema_is_not_rendered_not_that_there_is_no_connector()
    {
        var connector = new Birko.Data.SQL.Connectors.SqLiteConnector(
            new Birko.Data.SQL.SqLite.Stores.SqLiteSettings(System.IO.Path.GetTempPath(), $"birko-t1129-{Guid.NewGuid():N}.db"));
        var refusal = FluentActions.Invoking(() => ViewSqlGenerator.GenerateCreateViewSql(typeof(T272GenView), "t272_gen_view", connector: connector))
            .Should().Throw<NotSupportedException>().Which.Message;

        refusal.Should().Be("View 't272_gen_view' reads T272GenEvts, declared in a schema; a migration writes a view's tables "
            + "under their bare names and does not render a schema (a qualifier or a schema__ prefix, by provider), so the view "
            + "would read the default schema. Create the view through the connector's CreateView instead.");
        refusal.Should().NotContain("no connector");
    }
}
