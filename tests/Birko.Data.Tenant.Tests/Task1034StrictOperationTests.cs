using System;
using System.Threading.Tasks;
using Birko.Data.InMemory.Stores;
using Birko.Data.Stores;
using Birko.Data.Tenant.Models;
using Birko.Data.Tenant.Stores;
using FluentAssertions;
using Xunit;
using Doc = Birko.Data.Tenant.Tests.ModelByTenantAndWrapperTests.Doc;

namespace Birko.Data.Tenant.Tests;

/// <summary>
/// TASK-1034 (CR-L419): under <see cref="TenantIsolationMode.Strict"/> with no tenant in scope, a filtered update or delete
/// is refused with a <see cref="TenantScopeRequiredException"/> naming that operation. The strict check was reached through
/// the read filter and named every refusal <c>"read"</c>, so a host that logs or maps by operation reported a read for a
/// delete. Sync and async; a read and a count still say <c>"read"</c>.
/// </summary>
public class Task1034StrictOperationTests
{
    private static readonly PropertyUpdate<Doc> SetName = new PropertyUpdate<Doc>().Set(d => d.Name, "x");

    private static TenantBulkStoreWrapper<InMemoryStore<Doc>, Doc> Sync()
        => new(new InMemoryStore<Doc>(), new TenantContext(), TenantIsolationMode.Strict);

    private static AsyncTenantBulkStoreWrapper<AsyncInMemoryStore<Doc>, Doc> Async()
        => new(new AsyncInMemoryStore<Doc>(), new TenantContext(), TenantIsolationMode.Strict);

    private static void Refused(Action act, string operation)
        => act.Should().Throw<TenantScopeRequiredException>().Which.Operation.Should().Be(operation);

    private static async Task RefusedAsync(Func<Task> act, string operation)
        => (await act.Should().ThrowAsync<TenantScopeRequiredException>()).Which.Operation.Should().Be(operation);

    [Fact]
    public void A_filtered_update_and_delete_name_their_operation()
    {
        var store = Sync();

        Refused(() => store.Update(d => d.Name == "a", SetName), "update");
        Refused(() => store.Update(d => d.Name == "a", d => d.Name = "b"), "update");
        Refused(() => store.Delete(d => d.Name == "a"), "delete");
    }

    [Fact]
    public async Task A_filtered_update_and_delete_name_their_operation_async()
    {
        var store = Async();

        await RefusedAsync(() => store.UpdateAsync(d => d.Name == "a", SetName), "update");
        await RefusedAsync(() => store.UpdateAsync(d => d.Name == "a", d => d.Name = "b"), "update");
        await RefusedAsync(() => store.DeleteAsync(d => d.Name == "a"), "delete");
    }

    [Fact]
    public async Task A_read_and_a_count_still_say_read()
    {
        Refused(() => Sync().Count(d => d.Name == "a"), "read");
        await RefusedAsync(() => Async().CountAsync(d => d.Name == "a"), "read");
        await RefusedAsync(() => Async().ReadAsync(filter: null), "read");
    }
}
