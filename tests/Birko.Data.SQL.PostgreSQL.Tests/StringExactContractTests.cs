using Birko.Data.SQL.PostgreSQL.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;
using Xunit.Abstractions;

namespace Birko.Data.SQL.PostgreSQL.Tests;

/// <summary>TASK-1054's exact string equality contract (<c>tests/Shared/StoreContract</c>) on PostgreSQL.</summary>
public sealed class PostgreSQLStringExactContractTests : StringExactContract
{
    // The shared row carries no SQL attribute, so the provider is told its table.
    static PostgreSQLStringExactContractTests() => Birko.Data.SQL.DataBase.RegisterTableName(typeof(StringExactRow), StringExactContract.TableName);

    private readonly PostgreSQLLive _live;

    public PostgreSQLStringExactContractTests(ITestOutputHelper output) => _live = new PostgreSQLLive(output);

    protected override bool Ready() => _live.Ready();

    protected override IAsyncBulkStore<StringExactRow> NewStore()
    {
        var store = new AsyncPostgreSQLStore<StringExactRow>();
        store.SetSettings(_live.Settings());
        store.DestroyAsync().GetAwaiter().GetResult();
        return store;
    }
}
