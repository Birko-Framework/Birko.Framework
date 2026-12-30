using System; using FluentAssertions; using Xunit;
using Birko.Data.SQL.Connectors; using Birko.Data.SQL.SqLite.Stores;
namespace Birko.Data.SQL.SqLite.Tests;
/// <summary>TASK-183: SH-L265, and SH-L250 (the connector cache) on SQLite.</summary>
public class Task183SqLiteSettingsTests
{
    [Fact] public void A_name_alone_is_a_relative_file()
        => new SqLiteSettings { Name = "app.db" }.GetConnectionString().Should().Contain("Data Source=app.db");
    [Fact] public void No_name_is_refused_rather_than_a_temporary_database()
    {
        var act = () => new SqLiteSettings { Location = "dir" }.GetConnectionString();
        act.Should().Throw<InvalidOperationException>().WithMessage("*Name*");
    }
    [Fact] public void A_connector_for_one_id_with_other_values_is_refused()
    {
        var dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "task183-" + Guid.NewGuid().ToString("N"));
        var first = new SqLiteSettings(dir, "a.db") { CommandTimeout = 30 };
        var connector = DataBase.GetConnector<SqLiteConnector>(first);
        DataBase.GetConnector<SqLiteConnector>(new SqLiteSettings(dir, "a.db") { CommandTimeout = 30 }).Should().BeSameAs(connector);
        var act = () => DataBase.GetConnector<SqLiteConnector>(new SqLiteSettings(dir, "a.db") { CommandTimeout = 99 });
        act.Should().Throw<InvalidOperationException>().WithMessage("*already exists with other values*");
        var actAsync = () => DataBase.GetAsyncConnector<SqLiteConnector>(new SqLiteSettings(dir, "b.db") { CommandTimeout = 1 });
        actAsync.Should().NotThrow();
        var actAsync2 = () => DataBase.GetAsyncConnector<SqLiteConnector>(new SqLiteSettings(dir, "b.db") { CommandTimeout = 2 });
        actAsync2.Should().Throw<InvalidOperationException>();
    }
}
