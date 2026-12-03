using System;
using System.IO;
using Birko.Data.SQL.SqLite.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;

namespace Birko.Data.SQL.SqLite.Tests;

/// <summary>TASK-1054's exact string equality contract (<c>tests/Shared/StoreContract</c>) on SQLite.</summary>
public sealed class SQLiteStringExactContractTests : StringExactContract, IDisposable
{
    // The shared row carries no SQL attribute, so the provider is told its table.
    static SQLiteStringExactContractTests() => Birko.Data.SQL.DataBase.RegisterTableName(typeof(StringExactRow), StringExactContract.TableName);

    private readonly string _root = Path.Combine(Path.GetTempPath(), "birko-sqlite-1054-" + Guid.NewGuid().ToString("N"));

    public SQLiteStringExactContractTests() => Directory.CreateDirectory(_root);

    protected override IAsyncBulkStore<StringExactRow> NewStore()
    {
        var store = new AsyncSQLiteStore<StringExactRow>();
        store.SetSettings(new SqLiteSettings(_root, $"t1054-{Guid.NewGuid():N}.db"));
        return store;
    }

    public void Dispose() => TestTempDirectory.Delete(_root);
}
