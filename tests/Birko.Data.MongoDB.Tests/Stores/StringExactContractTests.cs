using System;
using Birko.Data.MongoDB.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;
using Xunit.Abstractions;

namespace Birko.Data.MongoDB.Tests.Stores;

/// <summary>TASK-1054's exact string equality contract (<c>tests/Shared/StoreContract</c>) on MongoDB, live.</summary>
public sealed class MongoStringExactContractTests : StringExactContract, IDisposable
{
    private readonly MongoLive _live;

    public MongoStringExactContractTests(ITestOutputHelper output) => _live = new MongoLive(output);

    protected override bool Ready() => _live.Ready();
    /// <summary>TASK-1159 (measured live): the driver refuses StartsWith/Contains/EndsWith with any comparison; string.Equals ignoring case answered wrongly for non-ASCII and is refused by MongoStringComparison.</summary>
    protected override string? RefusesStringMethod(string method, StringComparison comparison) => "MongoDB refuses StringComparison arguments by name (TASK-1159: string.Equals ignoring case folded ASCII only)";

    protected override IAsyncBulkStore<StringExactRow> NewStore()
    {
        var store = new AsyncMongoDBStore<StringExactRow>();
        store.SetSettings(_live.NewSettings());
        return store;
    }

    public void Dispose() => _live.Dispose();
}
