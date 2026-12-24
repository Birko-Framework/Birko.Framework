using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.SqLite.Stores;
using Birko.Data.SQL.Views;
using Birko.Data.Views;
using FluentAssertions;
using Xunit;

namespace Birko.Data.SQL.Views.Tests;

/// <summary>
/// TASK-1139: <c>SqlViewManager.RefreshAsync</c> is virtual, as its comment always promised: a subclass that manages a
/// materialized view overrides it, and a call through <see cref="IViewManager"/> or the base type reaches the override.
/// It was not virtual, so a subclass could only re-implement the interface method, and the base type's call did nothing.
/// The base stays a no-op: the views it creates are ordinary ones the server keeps current.
/// </summary>
public sealed class Task1139SqlViewManagerRefreshTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"birko-t1139-{Guid.NewGuid():N}");

    public Task1139SqlViewManagerRefreshTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try { Directory.Delete(_root, true); } catch { }
    }

    private sealed class RefreshingManager(AbstractConnector connector) : SqlViewManager(connector)
    {
        public string? Refreshed { get; private set; }

        public override Task RefreshAsync(string viewName, CancellationToken ct = default)
        {
            Refreshed = viewName;
            return Task.CompletedTask;
        }
    }

    private AbstractConnector Connector() => new SqLiteConnector(new SqLiteSettings(_root, "t1139.db"));

    [Fact]
    public async Task A_subclass_override_is_reached_through_the_base_type()
    {
        var manager = new RefreshingManager(Connector());
        SqlViewManager asBase = manager;

        await asBase.RefreshAsync("v1139");

        manager.Refreshed.Should().Be("v1139");
    }

    [Fact]
    public async Task A_subclass_override_is_reached_through_the_interface()
    {
        var manager = new RefreshingManager(Connector());
        IViewManager asInterface = manager;

        await asInterface.RefreshAsync("v1139");

        manager.Refreshed.Should().Be("v1139");
    }

    [Fact]
    public async Task The_base_manager_refresh_is_a_no_op()
        => await new SqlViewManager(Connector()).Invoking(m => m.RefreshAsync("any")).Should().NotThrowAsync();
}
