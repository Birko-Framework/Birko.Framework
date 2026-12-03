using Birko.Data.InMemory.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;

namespace Birko.Data.InMemory.Tests;

/// <summary>TASK-1025's char filter contract (<c>tests/Shared/StoreContract</c>) on the in-memory store.</summary>
public sealed class InMemoryCharFilterContractTests : CharFilterContract
{
    protected override bool OrdersChars => true;   // it runs the compiled delegate

    protected override IAsyncBulkStore<CharFilterRow> NewStore() => new AsyncInMemoryStore<CharFilterRow>();
}
