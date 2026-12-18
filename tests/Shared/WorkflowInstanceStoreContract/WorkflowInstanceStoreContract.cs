using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Birko.Workflow.Core;
using Birko.Workflow.Execution;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Birko.Tests.Shared.Workflow;

/// <summary>
/// TASK-446 — the <see cref="IWorkflowInstanceStore{TData}"/> contract, written once and run by every backend's test
/// project through a sealed binding. Every assertion is a row read back, never "it did not throw": the two high findings
/// that lived in these stores (SH-H056, SH-H057) were silent by construction, because a foreign payload deserializes into
/// the wrong <c>TData</c> with every member defaulted.
/// </summary>
/// <remarks>
/// A binding supplies the store, a read of the persisted row past <c>ToInstance&lt;T&gt;</c>, and the gate. A live
/// backend's gate skips with output when its server variable is unset and throws under <c>BIRKO_REQUIRE_LIVE</c>
/// (<see cref="LiveGate"/>). Each binding is a fresh database, collection, index or directory, so these facts may count
/// every row they see.
/// </remarks>
public abstract class WorkflowInstanceStoreContract : IAsyncLifetime
{
    protected WorkflowInstanceStoreContract(ITestOutputHelper output) => Output = output;

    /// <summary>Runs before each fact, gated or not: a live binding checks its own variable before touching a server.</summary>
    public virtual Task InitializeAsync() => Task.CompletedTask;

    /// <summary>Runs after each fact: a live binding drops what it created.</summary>
    public virtual Task DisposeAsync() => Task.CompletedTask;

    protected ITestOutputHelper Output { get; }

    /// <summary>The persisted row, read with the backend's own store rather than through the instance store.</summary>
    public sealed record RawRow(string WorkflowName, string CurrentState, int Status, string Payload);

    public sealed class OrderData
    {
        public string OrderId { get; set; } = string.Empty;
        public decimal Amount { get; set; }
    }

    public sealed class InvoiceData
    {
        public string InvoiceNumber { get; set; } = string.Empty;
    }

    /// <summary>False skips the fact (a live server is not configured); the binding reports why.</summary>
    protected abstract bool Ready();

    protected abstract IWorkflowInstanceStore<T> StoreFor<T>() where T : class;

    protected abstract Task<RawRow?> RawRowAsync(Guid id);

    /// <summary>Read-after-write lag, for a backend that has it (Elasticsearch refreshes here).</summary>
    protected virtual Task SettleAsync() => Task.CompletedTask;

    /// <summary>
    /// Pause between saves whose order the ordering facts assert, so <c>UpdatedAt</c> differs at the column's precision.
    /// </summary>
    protected virtual TimeSpan TimestampStep => TimeSpan.FromMilliseconds(20);

    /// <summary>The gate every live binding uses: skip with output, or fail under <c>BIRKO_REQUIRE_LIVE</c>.</summary>
    protected bool LiveGate(string variable)
    {
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(variable))) return true;
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("BIRKO_REQUIRE_LIVE")))
            throw new InvalidOperationException($"{variable} is not set but BIRKO_REQUIRE_LIVE is.");
        Output.WriteLine($"SKIPPED: {variable} not set.");
        return false;
    }

    private const string Orders = "OrderApproval";
    private const string Invoices = "InvoiceApproval";

    private static WorkflowInstance<T> Instance<T>(Guid id, string state, WorkflowStatus status, T data, params StateChangeRecord[] history)
        where T : class =>
        WorkflowInstance<T>.Restore(id, state, status, data, history.ToList());

    /// <summary>A copy built at <paramref name="version"/>: the version a save of it must find stored (TASK-1093).</summary>
    private static WorkflowInstance<T> InstanceAt<T>(long version, Guid id, string state, WorkflowStatus status, T data, params StateChangeRecord[] history)
        where T : class =>
        WorkflowInstance<T>.Restore(id, state, status, data, history.ToList(), version);

    private static WorkflowInstance<OrderData> Order(Guid id, string state, WorkflowStatus status = WorkflowStatus.Active, string orderId = "ORD-1", decimal amount = 1m, long version = 0) =>
        InstanceAt(version, id, state, status, new OrderData { OrderId = orderId, Amount = amount });

    private async Task<Guid> SaveOrderAsync(IWorkflowInstanceStore<OrderData> store, string state, WorkflowStatus status = WorkflowStatus.Active, string orderId = "ORD-1")
    {
        var id = Guid.NewGuid();
        await store.SaveAsync(Orders, Order(id, state, status, orderId));
        return id;
    }

    // ---- SaveAsync / LoadAsync --------------------------------------------------------------------------------

    [Fact]
    public async Task SaveAsync_inserts_a_row_that_LoadAsync_returns_whole()
    {
        if (!Ready()) return;
        var store = StoreFor<OrderData>();
        var id = Guid.NewGuid();
        var at = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);

        var returned = await store.SaveAsync(Orders, Instance(id, "Submitted", WorkflowStatus.Active,
            new OrderData { OrderId = "ORD-42", Amount = 12.5m }, new StateChangeRecord("Draft", "Submitted", "submit", at)));
        await SettleAsync();

        returned.Should().Be(id);
        var row = await RawRowAsync(id);
        row.Should().NotBeNull();
        row!.WorkflowName.Should().Be(Orders);
        row.CurrentState.Should().Be("Submitted");
        row.Status.Should().Be((int)WorkflowStatus.Active);
        row.Payload.Should().Contain("ORD-42");

        var loaded = await store.LoadAsync(id);
        loaded.Should().NotBeNull();
        loaded!.InstanceGuid.Should().Be(id);
        loaded.CurrentState.Should().Be("Submitted");
        loaded.Status.Should().Be(WorkflowStatus.Active);
        loaded.Data.OrderId.Should().Be("ORD-42");
        loaded.Data.Amount.Should().Be(12.5m);
        loaded.History.Should().ContainSingle();
        loaded.History[0].FromState.Should().Be("Draft");
        loaded.History[0].ToState.Should().Be("Submitted");
        loaded.History[0].Trigger.Should().Be("submit");
    }

    [Fact]
    public async Task SaveAsync_on_an_existing_instance_updates_that_row_and_adds_none()
    {
        if (!Ready()) return;
        var store = StoreFor<OrderData>();
        var id = Guid.NewGuid();
        var at = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
        await store.SaveAsync(Orders, Order(id, "Draft", amount: 1m));
        await SettleAsync();

        // TASK-1093: a copy built afresh is saved at the version stored (1, after the first save).
        var returned = await store.SaveAsync(Orders, InstanceAt(1, id, "Approved", WorkflowStatus.Completed,
            new OrderData { OrderId = "ORD-1", Amount = 250m },
            new StateChangeRecord("Draft", "Submitted", "submit", at),
            new StateChangeRecord("Submitted", "Approved", "approve", at.AddMinutes(1))));
        await SettleAsync();

        returned.Should().Be(id);
        var row = await RawRowAsync(id);
        row!.CurrentState.Should().Be("Approved");
        row.Status.Should().Be((int)WorkflowStatus.Completed);

        var loaded = await store.LoadAsync(id);
        loaded!.Data.Amount.Should().Be(250m);
        loaded.History.Select(h => h.ToState).Should().Equal("Submitted", "Approved");

        (await store.FindByWorkflowNameAsync(Orders)).Should().ContainSingle("an update must not insert a second row");
    }

    // ---- TASK-1093: a save is applied only over the version it was loaded with ------------------------------------

    [Fact]
    public async Task Each_save_bumps_the_version_the_instance_and_a_load_carry()
    {
        if (!Ready()) return;
        var store = StoreFor<OrderData>();
        var instance = Order(Guid.NewGuid(), "Draft");
        instance.Version.Should().Be(0, "never saved");

        await store.SaveAsync(Orders, instance);
        instance.Version.Should().Be(1);
        await store.SaveAsync(Orders, instance);
        await SettleAsync();
        instance.Version.Should().Be(2, "saving the same object again is not stale: it carries the version it wrote");

        (await store.LoadAsync(instance.InstanceGuid))!.Version.Should().Be(2);
    }

    [Fact]
    public async Task A_copy_loaded_before_another_save_is_refused_and_writes_nothing()
    {
        if (!Ready()) return;
        var store = StoreFor<OrderData>();
        var id = await SaveOrderAsync(store, "Submitted");
        await SettleAsync();
        var first = (await store.LoadAsync(id))!;
        var second = (await store.LoadAsync(id))!;

        first.Data.Amount = 100m;
        await store.SaveAsync(Orders, first);
        await SettleAsync();
        second.Data.Amount = 999m;
        var refused = await FluentActions.Awaiting(() => store.SaveAsync(Orders, second))
            .Should().ThrowAsync<WorkflowConcurrencyException>();
        await SettleAsync();

        refused.Which.InstanceGuid.Should().Be(id);
        refused.Which.ExpectedVersion.Should().Be(1);
        refused.Which.StoredVersion.Should().Be(2);
        second.Version.Should().Be(1, "a refused save does not move the copy's version");
        var stored = (await store.LoadAsync(id))!;
        stored.Data.Amount.Should().Be(100m, "the first save stands");
        stored.Version.Should().Be(2);
    }

    [Fact]
    public async Task A_copy_of_an_instance_deleted_since_it_was_loaded_is_refused_not_recreated()
    {
        if (!Ready()) return;
        var store = StoreFor<OrderData>();
        var id = await SaveOrderAsync(store, "Submitted");
        await SettleAsync();
        var copy = (await store.LoadAsync(id))!;
        await store.DeleteAsync(id);
        await SettleAsync();

        var refused = await FluentActions.Awaiting(() => store.SaveAsync(Orders, copy))
            .Should().ThrowAsync<WorkflowConcurrencyException>();
        await SettleAsync();

        refused.Which.StoredVersion.Should().BeNull();
        (await store.LoadAsync(id)).Should().BeNull("saving would undo the delete");
    }

    [Fact]
    public async Task Of_concurrent_saves_of_one_loaded_version_exactly_one_is_applied()
    {
        if (!Ready()) return;
        var store = StoreFor<OrderData>();
        var id = await SaveOrderAsync(store, "Submitted");
        await SettleAsync();
        var copies = new List<WorkflowInstance<OrderData>>();
        for (var i = 0; i < 8; i++) copies.Add((await store.LoadAsync(id))!);
        for (var i = 0; i < copies.Count; i++) copies[i].Data.Amount = i + 1;

        var outcomes = await Task.WhenAll(copies.Select(async c =>
        {
            try { await store.SaveAsync(Orders, c); return true; }
            catch (WorkflowConcurrencyException) { return false; }
        }));
        await SettleAsync();

        outcomes.Count(o => o).Should().Be(1, "the version check and the write are one decision");
        var winner = copies[Array.IndexOf(outcomes, true)];
        var stored = (await store.LoadAsync(id))!;
        stored.Data.Amount.Should().Be(winner.Data.Amount);
        stored.Version.Should().Be(2);
    }

    /// <summary>
    /// Concurrent first saves of one new instance: one creates it, and every other is the same conflict — the key's
    /// refusal of a second create is reported as <see cref="WorkflowConcurrencyException"/>, not a store error.
    /// </summary>
    [Fact]
    public async Task Of_concurrent_first_saves_of_one_new_instance_one_creates_and_the_rest_conflict()
    {
        if (!Ready()) return;
        var store = StoreFor<OrderData>();
        var id = Guid.NewGuid();
        var copies = Enumerable.Range(1, 8).Select(i => Order(id, "Draft", amount: i)).ToList();

        var outcomes = await Task.WhenAll(copies.Select(async c =>
        {
            try { await store.SaveAsync(Orders, c); return true; }
            catch (WorkflowConcurrencyException) { return false; }
        }));
        await SettleAsync();

        outcomes.Count(o => o).Should().Be(1);
        var stored = (await store.LoadAsync(id))!;
        stored.Data.Amount.Should().Be(copies[Array.IndexOf(outcomes, true)].Data.Amount);
        (await store.FindByWorkflowNameAsync(Orders)).Should().ContainSingle();
    }

    [Fact]
    public async Task LoadAsync_of_an_unknown_id_is_null()
    {
        if (!Ready()) return;
        var store = StoreFor<OrderData>();
        await SaveOrderAsync(store, "Draft");
        await SettleAsync();

        (await store.LoadAsync(Guid.NewGuid())).Should().BeNull();
    }

    // ---- DeleteAsync ------------------------------------------------------------------------------------------

    [Fact]
    public async Task DeleteAsync_removes_that_row_and_only_that_row()
    {
        if (!Ready()) return;
        var store = StoreFor<OrderData>();
        var gone = await SaveOrderAsync(store, "Draft", orderId: "ORD-GONE");
        var kept = await SaveOrderAsync(store, "Draft", orderId: "ORD-KEPT");
        await SettleAsync();

        await store.DeleteAsync(gone);
        await SettleAsync();

        (await store.LoadAsync(gone)).Should().BeNull();
        (await RawRowAsync(gone)).Should().BeNull();
        (await store.LoadAsync(kept))!.Data.OrderId.Should().Be("ORD-KEPT");
        (await store.FindByWorkflowNameAsync(Orders)).Select(i => i.InstanceGuid).Should().Equal(kept);
    }

    [Fact]
    public async Task DeleteAsync_of_an_unknown_id_changes_nothing()
    {
        if (!Ready()) return;
        var store = StoreFor<OrderData>();
        var kept = await SaveOrderAsync(store, "Draft");
        await SettleAsync();

        await store.DeleteAsync(Guid.NewGuid());
        await SettleAsync();

        (await store.FindByWorkflowNameAsync(Orders)).Select(i => i.InstanceGuid).Should().Equal(kept);
    }

    // ---- Find* : filter, limit, order --------------------------------------------------------------------------

    [Fact]
    public async Task FindByState_returns_the_rows_in_that_state_newest_first_up_to_the_limit()
    {
        if (!Ready()) return;
        var store = StoreFor<OrderData>();
        var oldest = await SaveOrderAsync(store, "Submitted", orderId: "A");
        await Task.Delay(TimestampStep);
        var middle = await SaveOrderAsync(store, "Submitted", orderId: "B");
        await Task.Delay(TimestampStep);
        var newest = await SaveOrderAsync(store, "Submitted", orderId: "C");
        await SaveOrderAsync(store, "Draft", orderId: "D");
        await SettleAsync();

        (await store.FindByStateAsync(Orders, "Submitted")).Select(i => i.InstanceGuid)
            .Should().Equal(new[] { newest, middle, oldest }, "UpdatedAt descending, and the Draft row excluded");
        (await store.FindByStateAsync(Orders, "Submitted", limit: 2)).Select(i => i.InstanceGuid)
            .Should().Equal(newest, middle);
        (await store.FindByStateAsync(Orders, "Approved")).Should().BeEmpty();

        // Re-saving the oldest makes it the newest: the order is UpdatedAt, not insertion.
        await Task.Delay(TimestampStep);
        await store.SaveAsync(Orders, Order(oldest, "Submitted", orderId: "A", version: 1));
        await SettleAsync();
        (await store.FindByStateAsync(Orders, "Submitted", limit: 1)).Select(i => i.InstanceGuid).Should().Equal(oldest);
    }

    [Fact]
    public async Task FindByStatus_returns_the_rows_with_that_status_newest_first_up_to_the_limit()
    {
        if (!Ready()) return;
        var store = StoreFor<OrderData>();
        var older = await SaveOrderAsync(store, "Approved", WorkflowStatus.Completed, "A");
        await Task.Delay(TimestampStep);
        var newer = await SaveOrderAsync(store, "Rejected", WorkflowStatus.Completed, "B");
        await SaveOrderAsync(store, "Submitted", WorkflowStatus.Active, "C");
        await SettleAsync();

        (await store.FindByStatusAsync(Orders, WorkflowStatus.Completed)).Select(i => i.InstanceGuid)
            .Should().Equal(newer, older);
        (await store.FindByStatusAsync(Orders, WorkflowStatus.Completed, limit: 1)).Select(i => i.InstanceGuid)
            .Should().Equal(newer);
        (await store.FindByStatusAsync(Orders, WorkflowStatus.Faulted)).Should().BeEmpty();
    }

    [Fact]
    public async Task FindByWorkflowName_returns_that_workflows_rows_newest_first_up_to_the_limit()
    {
        if (!Ready()) return;
        var store = StoreFor<OrderData>();
        var older = await SaveOrderAsync(store, "Draft", orderId: "A");
        await Task.Delay(TimestampStep);
        var newer = await SaveOrderAsync(store, "Approved", WorkflowStatus.Completed, "B");
        await SettleAsync();

        (await store.FindByWorkflowNameAsync(Orders)).Select(i => i.InstanceGuid).Should().Equal(newer, older);
        (await store.FindByWorkflowNameAsync(Orders, limit: 1)).Select(i => i.InstanceGuid).Should().Equal(newer);
        (await store.FindByWorkflowNameAsync("SomethingElse")).Should().BeEmpty();
    }

    // ---- Two workflows in one table (SH-H056 / SH-H057) --------------------------------------------------------

    [Fact]
    public async Task Two_workflows_sharing_the_table_each_find_only_their_own_rows()
    {
        if (!Ready()) return;
        var orders = StoreFor<OrderData>();
        var invoices = StoreFor<InvoiceData>();
        var order = Guid.NewGuid();
        var invoice = Guid.NewGuid();
        // Same state and same status on both, so only the workflow-name conjunct can tell them apart.
        await orders.SaveAsync(Orders, Order(order, "Submitted", orderId: "ORD-9", amount: 5m));
        await invoices.SaveAsync(Invoices, Instance(invoice, "Submitted", WorkflowStatus.Active, new InvoiceData { InvoiceNumber = "INV-9" }));
        await SettleAsync();

        var byState = (await orders.FindByStateAsync(Orders, "Submitted")).ToList();
        byState.Select(i => i.InstanceGuid).Should().Equal(order);
        byState[0].Data.OrderId.Should().Be("ORD-9", "a foreign row would arrive as a defaulted OrderData");

        (await orders.FindByStatusAsync(Orders, WorkflowStatus.Active)).Select(i => i.InstanceGuid).Should().Equal(order);
        (await orders.FindByWorkflowNameAsync(Orders)).Select(i => i.InstanceGuid).Should().Equal(order);

        var theirs = (await invoices.FindByStateAsync(Invoices, "Submitted")).ToList();
        theirs.Select(i => i.InstanceGuid).Should().Equal(invoice);
        theirs[0].Data.InvoiceNumber.Should().Be("INV-9");
        (await invoices.FindByStatusAsync(Invoices, WorkflowStatus.Active)).Select(i => i.InstanceGuid).Should().Equal(invoice);
    }

    [Fact]
    public async Task A_save_onto_another_workflows_instance_is_refused_and_leaves_its_row_intact()
    {
        if (!Ready()) return;
        var invoices = StoreFor<InvoiceData>();
        var id = Guid.NewGuid();
        await invoices.SaveAsync(Invoices, Instance(id, "AwaitingSignature", WorkflowStatus.Active, new InvoiceData { InvoiceNumber = "INV-2026-0042" }));
        await SettleAsync();
        var before = await RawRowAsync(id);
        before.Should().NotBeNull();

        var orders = StoreFor<OrderData>();
        var act = async () => await orders.SaveAsync(Orders, Order(id, "Submitted", WorkflowStatus.Completed, "ORD-1", 99m));
        await act.Should().ThrowAsync<WorkflowInstanceOwnershipException>();
        await SettleAsync();

        var after = await RawRowAsync(id);
        after.Should().Be(before, "the row must not be relabelled, moved to another state or have its payload overwritten");
        after!.Payload.Should().Contain("INV-2026-0042");
        (await orders.FindByWorkflowNameAsync(Orders)).Should().BeEmpty("a refused save must not create a row either");
        (await invoices.LoadAsync(id))!.Data.InvoiceNumber.Should().Be("INV-2026-0042");
    }
}
