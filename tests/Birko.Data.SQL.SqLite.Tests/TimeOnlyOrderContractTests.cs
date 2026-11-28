using System;
using System.IO;
using Birko.Data.SQL.SqLite.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;

namespace Birko.Data.SQL.SqLite.Tests;

/// <summary>TASK-268's TimeOnly ordering contract on <see cref="AsyncSQLiteStore{T}"/>.</summary>
public sealed class SQLiteTimeOnlyOrderContractTests : TimeOnlyOrderContract, IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "birko-sqlite-268-" + Guid.NewGuid().ToString("N"));

    public SQLiteTimeOnlyOrderContractTests() => Directory.CreateDirectory(_root);

    protected override IAsyncBulkStore<TimeOnlyRow> NewStore()
    {
        var store = new AsyncSQLiteStore<TimeOnlyRow>();
        store.SetSettings(new SqLiteSettings(_root, $"t268-{Guid.NewGuid():N}.db"));
        return store;
    }

    public void Dispose() => TestTempDirectory.Delete(_root);
}
