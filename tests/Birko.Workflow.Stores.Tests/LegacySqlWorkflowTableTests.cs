using Birko.Data.SQL.SqLite.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared;
using Birko.Workflow.Core;
using Birko.Workflow.Stores;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Birko.Workflow.Stores.Tests;

/// <summary>
/// TASK-1032 — a table the deleted <c>Birko.Workflow.SQL</c> package wrote is read and updated by
/// <see cref="FactoryWorkflowInstanceStore{TData}"/> as it is. <c>Fixtures/LegacySqLiteWorkflowDatabase.sql</c> is that
/// package's SQLite database, dumped from a save it made (schema and row), before it was deleted.
/// </summary>
public sealed class LegacySqlWorkflowTableTests : IDisposable
{
    private static readonly Guid Id = Guid.Parse("6f1c0c55-1a2b-4c3d-9e8f-0a1b2c3d4e5f");
    private readonly string _dir = TestTempDirectory.Create("task1032-legacy");

    public sealed class Payload
    {
        public string OrderId { get; set; } = "";
        public decimal Amount { get; set; }
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        TestTempDirectory.Delete(_dir);
    }

    /// <summary>
    /// TASK-1093: the legacy table has no <c>Version</c> column, and schema-ensure never alters an existing table, so the
    /// host adds it — <c>EnsureColumns</c>, a nullable column whose null reads as version 0 — as an upgrade would.
    /// </summary>
    private async Task<FactoryWorkflowInstanceStore<Payload>> UpgradedLegacyStoreAsync()
    {
        var store = LegacyStore();
        await store.InitAsync();
        ((Birko.Data.SQL.Stores.ISqlConnectedStore)store.Store).Connector!
            .EnsureColumns(typeof(Birko.Workflow.Stores.Models.WorkflowInstanceModel))
            .Should().ContainSingle(d => d.Column == "Version");
        return store;
    }

    private FactoryWorkflowInstanceStore<Payload> LegacyStore()
    {
        var db = Path.Combine(_dir, "legacy.db");
        using (var c = new SqliteConnection($"Data Source={db}"))
        {
            c.Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "LegacySqLiteWorkflowDatabase.sql"));
            cmd.ExecuteNonQuery();
        }
        return new FactoryWorkflowInstanceStore<Payload>(StoreFactory.Create("SqLite", db, p => p.AddSqLite()));
    }

    [Fact]
    public async Task An_instance_the_SQL_package_wrote_loads_whole()
    {
        var loaded = await (await UpgradedLegacyStoreAsync()).LoadAsync(Id);

        loaded.Should().NotBeNull();
        loaded!.CurrentState.Should().Be("Submitted");
        loaded.Status.Should().Be(WorkflowStatus.Active);
        loaded.Data.OrderId.Should().Be("ORD-7");
        loaded.Data.Amount.Should().Be(12.5m);
        loaded.History.Should().ContainSingle().Which.Trigger.Should().Be("submit");
        loaded.Version.Should().Be(0, "the added column is null, read as version 0");
    }

    /// <summary>TASK-1093: without the upgrade the store fails loudly on the missing column; it never reads around it.</summary>
    [Fact]
    public async Task Before_the_Version_column_is_added_a_legacy_table_fails_loudly()
    {
        await FluentActions.Awaiting(() => LegacyStore().LoadAsync(Id)).Should().ThrowAsync<Exception>();
    }

    [Fact]
    public async Task It_is_found_by_name_state_and_status_and_a_save_updates_it_in_place()
    {
        var store = await UpgradedLegacyStoreAsync();

        (await store.FindByStateAsync("OrderApproval", "Submitted")).Should().ContainSingle();
        (await store.FindByStatusAsync("OrderApproval", WorkflowStatus.Active)).Should().ContainSingle();

        var instance = (await store.LoadAsync(Id))!;
        instance.Data.Amount = 20m;
        await store.SaveAsync("OrderApproval", instance);
        instance.Version.Should().Be(1);

        (await store.FindByWorkflowNameAsync("OrderApproval")).Should().ContainSingle().Which.Data.Amount.Should().Be(20m);
    }
}
