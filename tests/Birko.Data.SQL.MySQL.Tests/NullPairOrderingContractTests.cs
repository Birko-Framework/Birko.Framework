using Birko.Data.SQL.MySQL.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;
using Xunit.Abstractions;

namespace Birko.Data.SQL.MySQL.Tests;

/// <summary>TASK-1053's two-column null ordering contract (<c>tests/Shared/StoreContract</c>) on MySQL.</summary>
public sealed class MySQLNullPairOrderingContractTests : NullPairOrderingContract
{
    // The shared row carries no SQL attribute, so the provider is told its table.
    static MySQLNullPairOrderingContractTests() => Birko.Data.SQL.DataBase.RegisterTableName(typeof(NullPairRow), NullPairOrderingContract.TableName);

    private readonly MySQLLive _live;

    public MySQLNullPairOrderingContractTests(ITestOutputHelper output) => _live = new MySQLLive(output);

    protected override bool Ready() => _live.Ready();

    protected override IAsyncBulkStore<NullPairRow> NewStore()
    {
        var store = new AsyncMySQLStore<NullPairRow>();
        store.SetSettings(_live.Settings());
        store.DestroyAsync().GetAwaiter().GetResult();
        return store;
    }
}
