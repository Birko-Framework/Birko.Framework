using System;
using System.IO;
using Birko.Data.SQL.SqLite.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;

namespace Birko.Data.SQL.SqLite.Tests;

/// <summary>TASK-1025's char filter contract (<c>tests/Shared/StoreContract</c>) on SQLite.</summary>
public sealed class SQLiteCharFilterContractTests : CharFilterContract, IDisposable
{
    // The shared row carries no SQL attribute, so the provider is told its table.
    static SQLiteCharFilterContractTests() => Birko.Data.SQL.DataBase.RegisterTableName(typeof(CharFilterRow), CharFilterContract.TableName);

    private readonly string _root = Path.Combine(Path.GetTempPath(), "birko-sqlite-1025-" + Guid.NewGuid().ToString("N"));

    public SQLiteCharFilterContractTests() => Directory.CreateDirectory(_root);

    protected override bool OrdersChars => false;

    protected override IAsyncBulkStore<CharFilterRow> NewStore()
    {
        var store = new AsyncSQLiteStore<CharFilterRow>();
        store.SetSettings(new SqLiteSettings(_root, $"t1025-{Guid.NewGuid():N}.db"));
        return store;
    }

    public void Dispose() => TestTempDirectory.Delete(_root);
}
