using System;
using System.Collections.Generic;

namespace Birko.Security.AspNetCore;

/// <summary>
/// Represents the authenticated user for the current request.
/// Extracted from JWT claims or other authentication schemes.
/// </summary>
public interface ICurrentUser
{
    Guid? UserGuid { get; }
    string? Email { get; }
    Guid? TenantGuid { get; }
    IReadOnlySet<string> Roles { get; }
    IReadOnlySet<string> Permissions { get; }
    bool IsAuthenticated { get; }

    /// <summary>
    /// Gets a raw claim value by type. Returns null if not present.
    /// </summary>
    string? GetClaim(string claimType);

    /// <summary>
    /// The user's subject: the raw value of the claim <see cref="UserGuid"/> is read from (TASK-1035), unchanged. Unlike
    /// <see cref="UserGuid"/> it is present for a subject that is not a Guid, such as <c>github:4242</c> or
    /// <c>service:ci</c>. With no such claim it is <c>UserGuid?.ToString("D")</c>, and otherwise null.
    /// </summary>
    /// <remarks>
    /// This default is <c>UserGuid?.ToString("D")</c> only: the interface cannot know which claim an implementation maps
    /// to <see cref="UserGuid"/>, and guessing one would make the two disagree. An implementation whose users can have a
    /// subject that is not a Guid overrides it; <see cref="ClaimsCurrentUser"/> and
    /// <see cref="ResolvedPermissionsCurrentUser"/> read <see cref="ClaimMappingOptions.UserIdClaim"/>, the claim their
    /// <see cref="UserGuid"/> parses, so the choice of claim has one producer.
    /// </remarks>
    string? Subject => UserGuid?.ToString("D");
}
