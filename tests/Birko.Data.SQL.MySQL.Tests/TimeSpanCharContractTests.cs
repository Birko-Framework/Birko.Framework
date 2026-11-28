using Birko.Data.SQL.MySQL.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;
using Xunit.Abstractions;

namespace Birko.Data.SQL.MySQL.Tests;

/// <summary>TASK-150's TimeSpan / char? contract on <see cref="AsyncMySQLStore{T}"/>, live.</summary>
public sealed class MySQLTimeSpanCharContractTests : TimeSpanCharContract
{
    private readonly MySQLLive _live;
    public MySQLTimeSpanCharContractTests(ITestOutputHelper output) => _live = new MySQLLive(output);
    protected override bool Ready() => _live.Ready();

    protected override IAsyncBulkStore<TimeSpanCharRow> NewStore()
    {
        var store = new AsyncMySQLStore<TimeSpanCharRow>();
        store.SetSettings(_live.Settings());
        store.DestroyAsync().GetAwaiter().GetResult();
        return store;
    }
}
