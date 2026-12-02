using Birko.Data.InMemory.Stores;
using Birko.Data.JSON.Stores;
using Birko.Data.Stores;
using Birko.Security.Grants.Stores;
using Birko.Tests.Shared;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Birko.Security.Grants.Stores.Tests;

/// <summary>TASK-1042 — <c>AddBirkoGrantStores(factory)</c> registers both stores, and refuses a backend that cannot claim.</summary>
public sealed class GrantStoresRegistrationTests : IDisposable
{
    private readonly string _dir = TestTempDirectory.Create("task1042-di");

    public void Dispose() => TestTempDirectory.Delete(_dir);

    [Fact]
    public void Both_stores_are_registered_as_singletons_over_the_factory()
    {
        var factory = Birko.Data.Stores.StoreFactory.Create("InMemory", null, p => p.AddInMemory());
        using var provider = new ServiceCollection().AddBirkoGrantStores(factory).BuildServiceProvider();

        provider.GetRequiredService<IResourceGrantStore>().Should().BeOfType<FactoryResourceGrantStore>()
            .And.BeSameAs(provider.GetRequiredService<IResourceGrantStore>());
        provider.GetRequiredService<IInvitationStore>().Should().BeOfType<FactoryInvitationStore>();
    }

    [Fact]
    public void A_backend_that_cannot_claim_is_refused_at_registration()
    {
        var factory = Birko.Data.Stores.StoreFactory.Create("Json", _dir, p => p.AddJson());

        FluentActions.Invoking(() => new ServiceCollection().AddBirkoGrantStores(factory))
            .Should().Throw<ArgumentException>().WithMessage("*'Json' store backend cannot hold the grants*");
    }
}
