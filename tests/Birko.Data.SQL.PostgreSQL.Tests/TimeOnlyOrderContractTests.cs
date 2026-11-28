using Birko.Data.SQL.PostgreSQL.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;
using Xunit.Abstractions;

namespace Birko.Data.SQL.PostgreSQL.Tests;

/// <summary>TASK-268's TimeOnly ordering contract on <see cref="AsyncPostgreSQLStore{T}"/>, live.</summary>
public sealed class PostgreSQLTimeOnlyOrderContractTests : TimeOnlyOrderContract
{
    private readonly PostgreSQLLive _live;
    public PostgreSQLTimeOnlyOrderContractTests(ITestOutputHelper output) => _live = new PostgreSQLLive(output);
    protected override bool Ready() => _live.Ready();

    protected override IAsyncBulkStore<TimeOnlyRow> NewStore()
    {
        var store = new AsyncPostgreSQLStore<TimeOnlyRow>();
        store.SetSettings(_live.Settings());
        store.DestroyAsync().GetAwaiter().GetResult();
        return store;
    }
}
