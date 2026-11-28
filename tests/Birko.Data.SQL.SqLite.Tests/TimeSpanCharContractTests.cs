using System;
using System.IO;
using Birko.Data.SQL.SqLite.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;

namespace Birko.Data.SQL.SqLite.Tests;

/// <summary>TASK-150's TimeSpan / char? contract on <see cref="AsyncSQLiteStore{T}"/>.</summary>
public sealed class SQLiteTimeSpanCharContractTests : TimeSpanCharContract, IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "birko-sqlite-150-" + Guid.NewGuid().ToString("N"));

    public SQLiteTimeSpanCharContractTests() => Directory.CreateDirectory(_root);

    protected override IAsyncBulkStore<TimeSpanCharRow> NewStore()
    {
        var store = new AsyncSQLiteStore<TimeSpanCharRow>();
        store.SetSettings(new SqLiteSettings(_root, $"t150-{Guid.NewGuid():N}.db"));
        return store;
    }

    public void Dispose() => TestTempDirectory.Delete(_root);
}
