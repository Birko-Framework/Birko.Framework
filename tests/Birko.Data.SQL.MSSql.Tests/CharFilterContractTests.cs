using Birko.Data.SQL.MSSql.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;
using Xunit.Abstractions;

namespace Birko.Data.SQL.MSSql.Tests;

/// <summary>TASK-1025's char filter contract (<c>tests/Shared/StoreContract</c>) on SQL Server.</summary>
public sealed class SQLServerCharFilterContractTests : CharFilterContract
{
    // The shared row carries no SQL attribute, so the provider is told its table.
    static SQLServerCharFilterContractTests() => Birko.Data.SQL.DataBase.RegisterTableName(typeof(CharFilterRow), CharFilterContract.TableName);

    private readonly SQLServerLive _live;

    public SQLServerCharFilterContractTests(ITestOutputHelper output) => _live = new SQLServerLive(output);

    protected override bool Ready() => _live.Ready();

    protected override bool OrdersChars => false;

    protected override IAsyncBulkStore<CharFilterRow> NewStore()
    {
        var store = new AsyncMSSqlStore<CharFilterRow>();
        store.SetSettings(_live.Settings());
        store.DestroyAsync().GetAwaiter().GetResult();
        return store;
    }
}
