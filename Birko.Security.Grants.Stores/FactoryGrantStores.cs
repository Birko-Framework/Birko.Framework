using System;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Birko.Data.Stores;
using Birko.Security.Grants.Models;

namespace Birko.Security.Grants.Stores;

/// <summary>
/// The grants over a backend's store factory (TASK-1042, the user's decision): <see cref="IResourceGrantStore"/>'s lookups
/// are its default methods, read through the factory's store for <see cref="ResourceGrant"/>. It replaced
/// <c>Birko.Security.Grants.SQL</c>'s <c>SqlResourceGrantStore&lt;DB&gt;</c>.
/// </summary>
public class FactoryResourceGrantStore : ForwardingAsyncBulkStore<ResourceGrant>, IResourceGrantStore
{
    /// <exception cref="ArgumentException">The backend cannot hold the grants (<see cref="GrantStoreBackends"/>).</exception>
    public FactoryResourceGrantStore(IStoreFactory factory)
        : base(GrantStoreBackends.Require(factory).GetAsyncStore<ResourceGrant>())
    {
    }
}

/// <summary>
/// The invitations over a backend's store factory (TASK-1042). It exposes the backend's compare-and-set
/// (<see cref="IAsyncConditionalUpdateStore{T}"/>), which <c>InvitationService</c> claims, revokes and releases through,
/// so single use of an invitation holds across instances. It replaced <c>Birko.Security.Grants.SQL</c>'s
/// <c>SqlInvitationStore&lt;DB&gt;</c>.
/// </summary>
public class FactoryInvitationStore : ForwardingAsyncBulkStore<Invitation>, IInvitationStore, IAsyncConditionalUpdateStore<Invitation>
{
    /// <exception cref="ArgumentException">The backend cannot hold the grants (<see cref="GrantStoreBackends"/>).</exception>
    public FactoryInvitationStore(IStoreFactory factory)
        : base(GrantStoreBackends.Require(factory).GetAsyncStore<Invitation>())
    {
    }

    public virtual async Task<Invitation?> UpdateIfAsync(Guid guid, Expression<Func<Invitation, bool>> condition, Action<Invitation> update,
        CancellationToken ct = default)
    {
        var written = await ((IAsyncConditionalUpdateStore<Invitation>)Inner).UpdateIfAsync(guid, condition, update, ct).ConfigureAwait(false);
        await RefreshAsync(ct).ConfigureAwait(false);
        return written;
    }
}

/// <summary>Which backends can hold the grants (TASK-1042).</summary>
/// <remarks>
/// Redeeming an invitation is a one-time claim, so single use across instances needs the backend's compare-and-set
/// (<see cref="IAsyncConditionalUpdateStore{T}"/>). A backend whose store does not implement it (JSON, XML: they cannot
/// decide at once across processes) is refused when a grant store is built, by name in the message. Measured with the
/// two-instance claim contract (<c>Birko.Security.Grants.Stores.Tests</c>), each suite repeated; see the task.
/// </remarks>
public static class GrantStoreBackends
{
    /// <summary><paramref name="factory"/>, when its backend's store can claim an invitation atomically.</summary>
    /// <exception cref="ArgumentException">It cannot; the message names the backend.</exception>
    public static IStoreFactory Require(IStoreFactory factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        var store = factory.GetAsyncStore<Invitation>();
        if (store is IAsyncConditionalUpdateStore<Invitation>) return factory;
        throw new ArgumentException(
            $"The '{factory.Backend}' store backend cannot hold the grants: its store for Invitation ({store.GetType().Name}) "
            + "does not implement IAsyncConditionalUpdateStore<Invitation>, so redeeming an invitation could not be claimed "
            + "atomically (two sign-ins could both redeem one invitation). Use a backend that can (SQL, MongoDB, RavenDB, "
            + "Cosmos DB, Elasticsearch, InMemory).", nameof(factory));
    }
}
