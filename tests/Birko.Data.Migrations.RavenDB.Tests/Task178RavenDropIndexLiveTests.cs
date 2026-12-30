using System;
using Birko.Data.Migrations.RavenDB.Context;
using Birko.Data.Patterns.IndexManagement;
using FluentAssertions;
using Raven.Client.Documents;
using Raven.Client.Documents.Operations.Indexes;
using Raven.Client.ServerWide;
using Raven.Client.ServerWide.Operations;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Data.Migrations.RavenDB.Tests;

/// <summary>TASK-178, SH-L189: DropIndex refuses an index of that name over another collection. Gated on BIRKO_RAVEN_URL.</summary>
public sealed class Task178RavenDropIndexLiveTests : IDisposable
{
    private static string? Url => Environment.GetEnvironmentVariable("BIRKO_RAVEN_URL");
    private readonly ITestOutputHelper _output;
    private readonly IDocumentStore? _store;
    private readonly string _db = "birko-task178-" + Guid.NewGuid().ToString("N");

    public Task178RavenDropIndexLiveTests(ITestOutputHelper output)
    {
        _output = output;
        if (string.IsNullOrWhiteSpace(Url))
        {
            const string message = "SKIPPED: no live RavenDB. Set BIRKO_RAVEN_URL; set BIRKO_REQUIRE_LIVE to make its absence a failure.";
            _output.WriteLine(message);
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE"))) throw new InvalidOperationException(message);
            return;
        }
        _store = new DocumentStore { Urls = new[] { Url! }, Database = _db }.Initialize();
        _store.Maintenance.Server.Send(new CreateDatabaseOperation(new DatabaseRecord(_db)));
    }

    public void Dispose()
    {
        if (_store == null) return;
        try { _store.Maintenance.Server.Send(new DeleteDatabasesOperation(_db, hardDelete: true)); } catch { }
        _store.Dispose();
    }

    [Fact]
    public void An_index_over_another_collection_is_not_dropped()
    {
        if (_store == null) return;
        var schema = new RavenDBSchemaBuilder(_store);
        schema.CreateIndex("Customers", "ByName").WithField("Name").Build();

        var wrong = () => schema.DropIndex("Orders", "ByName");
        wrong.Should().Throw<InvalidOperationException>().WithMessage("*does not read collection 'Orders'*");
        _store.Maintenance.Send(new GetIndexOperation("ByName")).Should().NotBeNull("the Customers index is still there");

        schema.DropIndex("Customers", "ByName");
        _store.Maintenance.Send(new GetIndexOperation("ByName")).Should().BeNull();
    }
}
