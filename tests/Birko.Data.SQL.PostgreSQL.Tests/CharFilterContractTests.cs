using Birko.Data.SQL.PostgreSQL.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;
using Xunit.Abstractions;

namespace Birko.Data.SQL.PostgreSQL.Tests;

/// <summary>TASK-1025's char filter contract (<c>tests/Shared/StoreContract</c>) on PostgreSQL.</summary>
public sealed class PostgreSQLCharFilterContractTests : CharFilterContract
{
    // The shared row carries no SQL attribute, so the provider is told its table.
    static PostgreSQLCharFilterContractTests() => Birko.Data.SQL.DataBase.RegisterTableName(typeof(CharFilterRow), CharFilterContract.TableName);

    private readonly PostgreSQLLive _live;

    public PostgreSQLCharFilterContractTests(ITestOutputHelper output) => _live = new PostgreSQLLive(output);

    protected override bool Ready() => _live.Ready();

    protected override bool OrdersChars => false;

    protected override IAsyncBulkStore<CharFilterRow> NewStore()
    {
        var store = new AsyncPostgreSQLStore<CharFilterRow>();
        store.SetSettings(_live.Settings());
        store.DestroyAsync().GetAwaiter().GetResult();
        return store;
    }
}
