using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Birko.Security.Grants.Models;

namespace Birko.Security.Grants.Services;

/// <summary>An invitation just created, and its token — returned this once and never stored. Sending it is the host's job.</summary>
public sealed record InvitationCreated(Invitation Invitation, string Token);

/// <summary>A pending invitation on a resource; <see cref="IsTypeWide"/> when it offers the role on every resource of the type.</summary>
public sealed record PendingInvitationEntry(Invitation Invitation, bool IsTypeWide);

/// <summary>Where an invitation stands. When more than one applies, revoked wins over redeemed, and redeemed over expired.</summary>
public enum InvitationState
{
    Pending,
    Expired,
    Redeemed,
    Revoked,
}

/// <summary>
/// What the holder of an invitation link may learn before signing in (TASK-1046): its state and what it offers. Never the
/// invited email, the inviter or the token hash.
/// </summary>
public sealed record InvitationDescription(InvitationState State, string ResourceType, Guid? ResourceId, string Role, Guid? TenantGuid, DateTime ExpiresAt);

/// <summary>
/// Offers a role on a resource to an email address. Redemption happens at sign-in (<see cref="IGrantSignInService"/>),
/// and only for an email the identity provider marked verified.
/// </summary>
public interface IInvitationService
{
    /// <summary>
    /// Creates an invitation, authorized exactly as granting <paramref name="role"/> would be
    /// (<see cref="IGrantService.AuthorizeGrantAsync"/>). The email is trimmed and lower-cased.
    /// </summary>
    Task<InvitationCreated> CreateAsync(Guid callerGuid, string email, string resourceType, Guid? resourceId, string role, Guid? tenantGuid = null, CancellationToken ct = default);

    /// <summary>
    /// Revokes a pending invitation. The inviter may; so may anyone who could grant its role on its resource.
    /// Returns <c>false</c> when there is no such invitation or it is no longer pending (redeemed, revoked or expired).
    /// </summary>
    Task<bool> RevokeAsync(Guid callerGuid, Guid invitationGuid, CancellationToken ct = default);

    /// <summary>
    /// The pending invitations that apply to a resource — on it, or type-wide — in tenant scope (TASK-1046). Like
    /// <see cref="IGrantService.ListGranteesAsync"/> beside it, it checks no caller: the host decides who may see the list.
    /// </summary>
    Task<IReadOnlyList<PendingInvitationEntry>> ListPendingForResourceAsync(string resourceType, Guid resourceId, Guid? tenantGuid = null, CancellationToken ct = default);

    /// <summary>
    /// Reads an invitation from its link token without redeeming it, for a page that must say "expired", "already used" or
    /// "revoked" before sign-in (TASK-1046). <c>null</c> when no invitation has that token (or it is blank). Reveals only
    /// <see cref="InvitationDescription"/>'s fields.
    /// </summary>
    Task<InvitationDescription?> DescribeAsync(string token, CancellationToken ct = default);
}
