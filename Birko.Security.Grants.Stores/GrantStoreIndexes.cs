using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Birko.Data.Patterns.IndexManagement;
using Birko.Data.Stores;
using Birko.Security.Grants.Models;

namespace Birko.Security.Grants.Stores;

/// <summary>
/// The indexes the grant lookups read by, and the token hash's uniqueness (TASK-1042; the names are those of the deleted
/// <c>GrantSqlIndexes</c>, so an existing table's indexes are recognised and left alone).
/// </summary>
public static class GrantStoreIndexes
{
    /// <summary>(UserGuid, ResourceType): every <c>CanAsync</c> and <c>ListResourcesAsync</c>.</summary>
    public const string GrantsByUser = "IX_BirkoResourceGrants_User";

    /// <summary>(ResourceType, ResourceId): <c>ListGranteesAsync</c> and the last-owner count.</summary>
    public const string GrantsByResource = "IX_BirkoResourceGrants_Resource";

    /// <summary>(Email): pending invitations at sign-in.</summary>
    public const string InvitationsByEmail = "IX_BirkoInvitations_Email";

    /// <summary>(ResourceType, ResourceId): a resource's pending invitations (TASK-1046).</summary>
    public const string InvitationsByResource = "IX_BirkoInvitations_Resource";

    /// <summary>(TokenHash), unique: a token hash names exactly one invitation.</summary>
    public const string InvitationsByToken = "UX_BirkoInvitations_TokenHash";

    private static IndexDefinition Index(string name, bool unique, params string[] fields) =>
        new() { Name = name, Unique = unique, Fields = fields.Select(IndexField.Ascending).ToArray() };

    /// <summary>Every index the grant stores read by, per stored type.</summary>
    public static IReadOnlyDictionary<Type, IReadOnlyList<IndexDefinition>> Declared { get; } =
        new Dictionary<Type, IReadOnlyList<IndexDefinition>>
        {
            [typeof(ResourceGrant)] = new[]
            {
                Index(GrantsByUser, false, nameof(ResourceGrant.UserGuid), nameof(ResourceGrant.ResourceType)),
                Index(GrantsByResource, false, nameof(ResourceGrant.ResourceType), nameof(ResourceGrant.ResourceId)),
            },
            [typeof(Invitation)] = new[]
            {
                Index(InvitationsByEmail, false, nameof(Invitation.Email)),
                Index(InvitationsByToken, true, nameof(Invitation.TokenHash)),
                Index(InvitationsByResource, false, nameof(Invitation.ResourceType), nameof(Invitation.ResourceId)),
            },
        };

    /// <summary>
    /// Creates both stores' tables or collections and every declared index that is missing. Idempotent; call once at
    /// startup. An explicit schema call, so it throws on a failure (rule 49). On a backend whose factory cannot create
    /// indexes (no <see cref="IIndexingStoreFactory"/>), only the stores are initialised: the lookups still work,
    /// unindexed, and the token hash is unique only as far as the redeeming code keeps it.
    /// </summary>
    /// <exception cref="InvalidOperationException">An index could not be created; the message names each one.</exception>
    public static async Task EnsureAsync(IStoreFactory factory, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(factory);
        await factory.GetAsyncStore<ResourceGrant>().InitAsync(ct).ConfigureAwait(false);
        await factory.GetAsyncStore<Invitation>().InitAsync(ct).ConfigureAwait(false);
        if (factory is not IIndexingStoreFactory indexing) return;

        var failures = new List<IndexEnsureFailure>();
        foreach (var (type, indexes) in Declared)
        {
            failures.AddRange(await indexing.EnsureIndexesAsync(type, indexes, ct).ConfigureAwait(false));
        }
        if (failures.Count > 0)
        {
            throw new InvalidOperationException("The grant stores' indexes could not all be created: "
                + string.Join("; ", failures.Select(f => $"{f.ModelType.Name}.{f.IndexName}: {f.Error.Message}")), failures[0].Error);
        }
    }
}
