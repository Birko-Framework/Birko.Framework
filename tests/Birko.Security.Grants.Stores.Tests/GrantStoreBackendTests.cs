using Birko.Data.JSON.Stores;
using Birko.Data.Stores;
using Birko.Data.XML.Stores;
using Birko.Security.Grants.Stores;
using Birko.Tests.Shared;
using FluentAssertions;
using Xunit;

namespace Birko.Security.Grants.Stores.Tests;

/// <summary>
/// TASK-1042 — a backend whose store has no compare-and-set (<c>IAsyncConditionalUpdateStore</c>: JSON, XML) cannot claim
/// an invitation atomically across instances, and is refused by name when a grant store is built.
/// </summary>
public sealed class GrantStoreBackendTests : IDisposable
{
    private readonly string _dir = TestTempDirectory.Create("task1042-refusal");

    public void Dispose() => TestTempDirectory.Delete(_dir);

    [Theory]
    [InlineData("Json")]
    [InlineData("Xml")]
    public void A_backend_without_a_conditional_update_is_refused(string backend)
    {
        var factory = Birko.Data.Stores.StoreFactory.Create(backend, _dir, p => p.AddJson().AddXml());

        FluentActions.Invoking(() => new FactoryInvitationStore(factory)).Should().Throw<ArgumentException>()
            .WithMessage($"*'{backend}' store backend cannot hold the grants*IAsyncConditionalUpdateStore*");
        FluentActions.Invoking(() => new FactoryResourceGrantStore(factory)).Should().Throw<ArgumentException>();
    }
}
