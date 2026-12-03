using Birko.Data.InMemory.Stores;
using Birko.Data.Stores;
using Birko.Tests.Shared.StoreContract;

namespace Birko.Data.InMemory.Tests;

/// <summary>TASK-1053's two-column null ordering contract (<c>tests/Shared/StoreContract</c>) on the in-memory store.</summary>
public sealed class InMemoryNullPairOrderingContractTests : NullPairOrderingContract
{

    protected override IAsyncBulkStore<NullPairRow> NewStore() => new AsyncInMemoryStore<NullPairRow>();
}
