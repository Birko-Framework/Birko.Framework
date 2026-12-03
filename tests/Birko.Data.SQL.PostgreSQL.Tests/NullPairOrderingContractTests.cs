using Birko.Data.SQL.PostgreSQL.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;
using Xunit.Abstractions;

namespace Birko.Data.SQL.PostgreSQL.Tests;

/// <summary>TASK-1053's two-column null ordering contract (<c>tests/Shared/StoreContract</c>) on PostgreSQL.</summary>
public sealed class PostgreSQLNullPairOrderingContractTests : NullPairOrderingContract
{
    // The shared row carries no SQL attribute, so the provider is told its table.
    static PostgreSQLNullPairOrderingContractTests() => Birko.Data.SQL.DataBase.RegisterTableName(typeof(NullPairRow), NullPairOrderingContract.TableName);

    private readonly PostgreSQLLive _live;

    public PostgreSQLNullPairOrderingContractTests(ITestOutputHelper output) => _live = new PostgreSQLLive(output);

    protected override bool Ready() => _live.Ready();

    protected override IAsyncBulkStore<NullPairRow> NewStore()
    {
        var store = new AsyncPostgreSQLStore<NullPairRow>();
        store.SetSettings(_live.Settings());
        store.DestroyAsync().GetAwaiter().GetResult();
        return store;
    }
}
