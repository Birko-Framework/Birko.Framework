using System;
using Birko.Data.Stores;
using Microsoft.Extensions.DependencyInjection;

namespace Birko.Security.Grants.Stores;

/// <summary>Registers the grant stores over a backend's store factory (TASK-1042).</summary>
public static class GrantStoresServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="IResourceGrantStore"/> and <see cref="IInvitationStore"/> as singletons over
    /// <paramref name="factory"/>, as <c>AddOAuthServerStores(factory)</c> does for the OAuth server. The stores are built
    /// here, so a backend that cannot claim an invitation atomically (JSON, XML) is refused at registration. Create the
    /// tables and indexes once at startup with <see cref="GrantStoreIndexes.EnsureAsync"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> or <paramref name="factory"/> is null.</exception>
    /// <exception cref="ArgumentException">The backend cannot hold the grants (<see cref="GrantStoreBackends"/>).</exception>
    public static IServiceCollection AddBirkoGrantStores(this IServiceCollection services, IStoreFactory factory)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(factory);
        var grants = new FactoryResourceGrantStore(factory);
        var invitations = new FactoryInvitationStore(factory);
        services.AddSingleton<IResourceGrantStore>(grants);
        services.AddSingleton<IInvitationStore>(invitations);
        return services;
    }
}
