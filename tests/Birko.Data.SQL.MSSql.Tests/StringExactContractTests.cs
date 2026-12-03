using Birko.Data.SQL.MSSql.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;
using Xunit.Abstractions;

namespace Birko.Data.SQL.MSSql.Tests;

/// <summary>TASK-1054's exact string equality contract (<c>tests/Shared/StoreContract</c>) on SQL Server.</summary>
public sealed class SQLServerStringExactContractTests : StringExactContract
{
    // The shared row carries no SQL attribute, so the provider is told its table.
    static SQLServerStringExactContractTests() => Birko.Data.SQL.DataBase.RegisterTableName(typeof(StringExactRow), StringExactContract.TableName);

    private readonly SQLServerLive _live;

    public SQLServerStringExactContractTests(ITestOutputHelper output) => _live = new SQLServerLive(output);

    protected override bool Ready() => _live.Ready();

    protected override IAsyncBulkStore<StringExactRow> NewStore()
    {
        var store = new AsyncMSSqlStore<StringExactRow>();
        store.SetSettings(_live.Settings());
        store.DestroyAsync().GetAwaiter().GetResult();
        return store;
    }
}
