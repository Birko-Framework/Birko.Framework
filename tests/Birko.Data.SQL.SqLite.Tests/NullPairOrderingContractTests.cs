using System;
using System.IO;
using Birko.Data.SQL.SqLite.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;

namespace Birko.Data.SQL.SqLite.Tests;

/// <summary>TASK-1053's two-column null ordering contract (<c>tests/Shared/StoreContract</c>) on SQLite.</summary>
public sealed class SQLiteNullPairOrderingContractTests : NullPairOrderingContract, IDisposable
{
    // The shared row carries no SQL attribute, so the provider is told its table.
    static SQLiteNullPairOrderingContractTests() => Birko.Data.SQL.DataBase.RegisterTableName(typeof(NullPairRow), NullPairOrderingContract.TableName);

    private readonly string _root = Path.Combine(Path.GetTempPath(), "birko-sqlite-1053-" + Guid.NewGuid().ToString("N"));

    public SQLiteNullPairOrderingContractTests() => Directory.CreateDirectory(_root);

    protected override IAsyncBulkStore<NullPairRow> NewStore()
    {
        var store = new AsyncSQLiteStore<NullPairRow>();
        store.SetSettings(new SqLiteSettings(_root, $"t1053-{Guid.NewGuid():N}.db"));
        return store;
    }

    public void Dispose() => TestTempDirectory.Delete(_root);
}
