using System;
using System.Threading;
using System.Threading.Tasks;
using Birko.Data.SQL.Connectors;
using Birko.Data.Views;

namespace Birko.Data.SQL.Views;

/// <summary>
/// SQL implementation of <see cref="IViewManager"/>.
/// Uses the existing connector infrastructure for DDL operations.
/// </summary>
public class SqlViewManager : IViewManager
{
    private readonly AbstractConnector _connector;

    public SqlViewManager(AbstractConnector connector)
    {
        _connector = connector ?? throw new ArgumentNullException(nameof(connector));
    }

    public async Task EnsureAsync(ViewDefinition definition, CancellationToken ct = default)
    {
        // TASK-1140: refused by name, as the RavenDB, Elasticsearch and Cosmos DB managers refuse it (it was a NullReferenceException).
        if (definition == null) throw new ArgumentNullException(nameof(definition));
        ct.ThrowIfCancellationRequested();

        if (definition.QueryMode == Birko.Data.Views.ViewQueryMode.OnTheFly)
        {
            return;
        }

        var sqlView = SqlViewTranslator.Translate(definition);
        var viewName = definition.Name ?? sqlView.Name;

        if (string.IsNullOrEmpty(viewName))
        {
            throw new InvalidOperationException("View name is required for persistent views.");
        }

        // TASK-151 (SH-M406): "creates or updates", as IViewManager documents. An existing view was left as it was, so
        // after the definition changed (a new column, another join) Ensure reported success and every query read the
        // stale view. It is replaced, as RavenViewManager replaces its index.
        // Use genuine async DDL (threads ct) when the connector supports it (CR-H096).
        if (_connector is AbstractAsyncConnector asyncConnector)
        {
            if (await asyncConnector.ViewExistsAsync(viewName!, ct).ConfigureAwait(false))
            {
                await asyncConnector.DropViewAsync(viewName!, ct).ConfigureAwait(false);
            }
            await asyncConnector.CreateViewAsync(sqlView, viewName, ct).ConfigureAwait(false);
            return;
        }

        if (_connector.ViewExists(viewName!))
        {
            _connector.DropView(viewName!);
        }
        _connector.CreateView(sqlView, viewName);
    }

    public async Task DropAsync(string viewName, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(viewName))
        {
            throw new ArgumentException("View name cannot be null or empty.", nameof(viewName));
        }

        if (_connector is AbstractAsyncConnector asyncConnector)
        {
            await asyncConnector.DropViewAsync(viewName, ct).ConfigureAwait(false);
            return;
        }

        _connector.DropView(viewName);
    }

    public async Task<bool> ExistsAsync(string viewName, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(viewName))
        {
            throw new ArgumentException("View name cannot be null or empty.", nameof(viewName));
        }

        if (_connector is AbstractAsyncConnector asyncConnector)
        {
            return await asyncConnector.ViewExistsAsync(viewName, ct).ConfigureAwait(false);
        }

        return _connector.ViewExists(viewName);
    }

    /// <summary>
    /// A no-op: <see cref="EnsureAsync"/> creates ordinary views, which the server keeps current, and a SQL Server indexed
    /// view is maintained by the server too. A PostgreSQL materialized view is created and refreshed through its
    /// connector (<c>CreateMaterializedView</c> / <c>RefreshMaterializedViewAsync</c>), not by this manager; a subclass
    /// that manages one overrides this method.
    /// </summary>
    /// <remarks>
    /// TASK-1139: virtual. Its comment promised that derived classes override it, but it was not virtual, so a subclass
    /// could only re-implement the interface method and a call through the base type still did nothing.
    /// </remarks>
    public virtual Task RefreshAsync(string viewName, CancellationToken ct = default)
        => Task.CompletedTask;
}
