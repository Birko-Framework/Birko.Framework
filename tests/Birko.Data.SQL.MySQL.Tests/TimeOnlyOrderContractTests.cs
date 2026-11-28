using Birko.Data.SQL.MySQL.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;
using Xunit.Abstractions;

namespace Birko.Data.SQL.MySQL.Tests;

/// <summary>TASK-268's TimeOnly ordering contract on <see cref="AsyncMySQLStore{T}"/>, live.</summary>
public sealed class MySQLTimeOnlyOrderContractTests : TimeOnlyOrderContract
{
    private readonly MySQLLive _live;
    public MySQLTimeOnlyOrderContractTests(ITestOutputHelper output) => _live = new MySQLLive(output);
    protected override bool Ready() => _live.Ready();

    protected override IAsyncBulkStore<TimeOnlyRow> NewStore()
    {
        var store = new AsyncMySQLStore<TimeOnlyRow>();
        store.SetSettings(_live.Settings());
        store.DestroyAsync().GetAwaiter().GetResult();
        return store;
    }
}
