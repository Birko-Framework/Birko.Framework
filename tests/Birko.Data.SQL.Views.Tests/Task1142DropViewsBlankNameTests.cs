using System;
using System.IO;
using System.Threading.Tasks;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.SqLite.Stores;
using FluentAssertions;
using Xunit;

namespace Birko.Data.SQL.Views.Tests;

/// <summary>
/// TASK-1142: <c>DropViews(Async)</c> skips a whitespace name as it skips a null or empty one. It reached <c>DropView</c>,
/// which refuses it, so the batch threw partway, after the views before it were already dropped.
/// </summary>
public sealed class Task1142DropViewsBlankNameTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"birko-t1142-{Guid.NewGuid():N}");

    public Task1142DropViewsBlankNameTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try { Directory.Delete(_root, true); } catch { }
    }

    private SqLiteConnector Connector()
    {
        var connector = new SqLiteConnector(new SqLiteSettings(_root, "t1142.db"));
        using var connection = connector.CreateConnection(connector.Settings!);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "CREATE VIEW \"v1\" AS SELECT 1 AS x; CREATE VIEW \"v2\" AS SELECT 2 AS x;";
        command.ExecuteNonQuery();
        return connector;
    }

    [Fact]
    public void Sync_drops_every_named_view_and_skips_the_blank_ones()
    {
        var connector = Connector();
        connector.Invoking(c => c.DropViews(new[] { "v1", "   ", "", null!, "v2" })).Should().NotThrow();
        connector.ViewExists("v1").Should().BeFalse();
        connector.ViewExists("v2").Should().BeFalse();
    }

    [Fact]
    public async Task Async_drops_every_named_view_and_skips_the_blank_ones()
    {
        var connector = Connector();
        await connector.Invoking(c => c.DropViewsAsync(new[] { "v1", "\t", "v2" })).Should().NotThrowAsync();
        (await connector.ViewExistsAsync("v1")).Should().BeFalse();
        (await connector.ViewExistsAsync("v2")).Should().BeFalse();
    }
}
