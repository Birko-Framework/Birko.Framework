using Birko.Data.SQL.MSSql.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;
using Xunit.Abstractions;

namespace Birko.Data.SQL.MSSql.Tests;

/// <summary>TASK-150's TimeSpan / char? contract on <see cref="AsyncMSSqlStore{T}"/>, live.</summary>
public sealed class SQLServerTimeSpanCharContractTests : TimeSpanCharContract
{
    private readonly SQLServerLive _live;
    public SQLServerTimeSpanCharContractTests(ITestOutputHelper output) => _live = new SQLServerLive(output);
    protected override bool Ready() => _live.Ready();

    protected override IAsyncBulkStore<TimeSpanCharRow> NewStore()
    {
        var store = new AsyncMSSqlStore<TimeSpanCharRow>();
        store.SetSettings(_live.Settings());
        store.DestroyAsync().GetAwaiter().GetResult();
        return store;
    }
}
