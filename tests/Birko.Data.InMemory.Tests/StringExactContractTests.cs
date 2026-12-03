using Birko.Data.InMemory.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;

namespace Birko.Data.InMemory.Tests;

/// <summary>TASK-1054's exact string equality contract (<c>tests/Shared/StoreContract</c>) on the in-memory store.</summary>
public sealed class InMemoryStringExactContractTests : StringExactContract
{

    protected override IAsyncBulkStore<StringExactRow> NewStore() => new AsyncInMemoryStore<StringExactRow>();
}
