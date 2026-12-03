using Birko.Data.SQL.MySQL.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;
using Xunit.Abstractions;

namespace Birko.Data.SQL.MySQL.Tests;

/// <summary>TASK-1025's char filter contract (<c>tests/Shared/StoreContract</c>) on MySQL.</summary>
public sealed class MySQLCharFilterContractTests : CharFilterContract
{
    // The shared row carries no SQL attribute, so the provider is told its table.
    static MySQLCharFilterContractTests() => Birko.Data.SQL.DataBase.RegisterTableName(typeof(CharFilterRow), CharFilterContract.TableName);

    private readonly MySQLLive _live;

    public MySQLCharFilterContractTests(ITestOutputHelper output) => _live = new MySQLLive(output);

    protected override bool Ready() => _live.Ready();

    protected override bool OrdersChars => false;

    protected override IAsyncBulkStore<CharFilterRow> NewStore()
    {
        var store = new AsyncMySQLStore<CharFilterRow>();
        store.SetSettings(_live.Settings());
        store.DestroyAsync().GetAwaiter().GetResult();
        return store;
    }
}
