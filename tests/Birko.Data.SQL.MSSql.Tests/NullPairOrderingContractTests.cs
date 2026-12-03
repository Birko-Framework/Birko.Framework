using Birko.Data.SQL.MSSql.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;
using Xunit.Abstractions;

namespace Birko.Data.SQL.MSSql.Tests;

/// <summary>TASK-1053's two-column null ordering contract (<c>tests/Shared/StoreContract</c>) on SQL Server.</summary>
public sealed class SQLServerNullPairOrderingContractTests : NullPairOrderingContract
{
    // The shared row carries no SQL attribute, so the provider is told its table.
    static SQLServerNullPairOrderingContractTests() => Birko.Data.SQL.DataBase.RegisterTableName(typeof(NullPairRow), NullPairOrderingContract.TableName);

    private readonly SQLServerLive _live;

    public SQLServerNullPairOrderingContractTests(ITestOutputHelper output) => _live = new SQLServerLive(output);

    protected override bool Ready() => _live.Ready();

    protected override IAsyncBulkStore<NullPairRow> NewStore()
    {
        var store = new AsyncMSSqlStore<NullPairRow>();
        store.SetSettings(_live.Settings());
        store.DestroyAsync().GetAwaiter().GetResult();
        return store;
    }
}
