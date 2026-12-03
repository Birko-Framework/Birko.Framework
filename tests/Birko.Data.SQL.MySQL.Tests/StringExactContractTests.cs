using Birko.Data.SQL.MySQL.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;
using Xunit.Abstractions;

namespace Birko.Data.SQL.MySQL.Tests;

/// <summary>TASK-1054's exact string equality contract (<c>tests/Shared/StoreContract</c>) on MySQL.</summary>
public sealed class MySQLStringExactContractTests : StringExactContract
{
    // The shared row carries no SQL attribute, so the provider is told its table.
    static MySQLStringExactContractTests() => Birko.Data.SQL.DataBase.RegisterTableName(typeof(StringExactRow), StringExactContract.TableName);

    private readonly MySQLLive _live;

    public MySQLStringExactContractTests(ITestOutputHelper output) => _live = new MySQLLive(output);

    protected override bool Ready() => _live.Ready();

    protected override IAsyncBulkStore<StringExactRow> NewStore()
    {
        var store = new AsyncMySQLStore<StringExactRow>();
        store.SetSettings(_live.Settings());
        store.DestroyAsync().GetAwaiter().GetResult();
        return store;
    }
}
