using System;
using Birko.Communication.AspNetCore;

namespace Birko.Security.AspNetCore;

/// <summary>
/// The owner-or-admin rule for an <see cref="ICurrentUser"/> (TASK-541): a thin layer over
/// <see cref="OwnerAccess"/>, which owns the rule, so a handler and <c>OwnedCrudResults</c> decide the same way.
/// </summary>
/// <remarks>
/// This is why Birko.Security.AspNetCore imports Birko.Communication.AspNetCore (decided by the user 2026-10-18): the rule
/// lives below both, in the project with no Birko dependencies. A denied caller is answered 404, not 403, since owned data
/// is private (rule 65).
/// </remarks>
public static class CurrentUserOwnerAccessExtensions
{
    /// <summary>
    /// Whether the user sees every owner's resources: the wildcard <c>*</c> permission, or
    /// <paramref name="viewAllPermission"/> when one is given.
    /// </summary>
    public static bool SeesEverything(this ICurrentUser user, string? viewAllPermission = null)
    {
        if (user == null) throw new ArgumentNullException(nameof(user));
        return user.Permissions.Contains("*")
            || (!string.IsNullOrEmpty(viewAllPermission) && user.Permissions.Contains(viewAllPermission));
    }

    /// <summary>
    /// Whether the user may access a resource owned by <paramref name="owner"/>: it sees everything, or its
    /// <see cref="ICurrentUser.UserGuid"/> is present and equal to the owner. A null owner is never a match.
    /// </summary>
    /// <remarks>
    /// A user whose subject is not a Guid (<c>github:4242</c>) has no <see cref="ICurrentUser.UserGuid"/>, so it owns
    /// nothing by this overload: record and check such owners as strings, with the overload below.
    /// </remarks>
    public static bool CanAccess(this ICurrentUser user, Guid? owner, string? viewAllPermission = null)
    {
        if (user == null) throw new ArgumentNullException(nameof(user));
        return OwnerAccess.CanAccess(user.UserGuid, owner, user.SeesEverything(viewAllPermission));
    }

    /// <summary>
    /// The same rule for a string owner id, compared ordinally: the owner is the user's
    /// <see cref="ICurrentUser.Subject"/> (<c>github:4242</c>, <c>service:ci</c>, or a Guid as the token wrote it), or its
    /// <see cref="ICurrentUser.UserGuid"/> in <c>"D"</c> form. A null or empty caller or owner is never a match.
    /// </summary>
    /// <remarks>
    /// TASK-1035: this compared only <c>UserGuid?.ToString("D")</c>, which is null for a subject that is not a Guid, so every
    /// GitHub sign-in and API key was refused its own resources. Both forms are read from the same claim, so accepting
    /// either matches no one else: an owner stored raw (DraCode stores the subject) and one stored as a <c>"D"</c> Guid
    /// both keep matching, whatever case or format the token used.
    /// </remarks>
    public static bool CanAccess(this ICurrentUser user, string? owner, string? viewAllPermission = null)
    {
        if (user == null) throw new ArgumentNullException(nameof(user));
        return user.SeesEverything(viewAllPermission)
            || OwnerAccess.CanAccess(user.Subject, owner)
            || OwnerAccess.CanAccess(user.UserGuid?.ToString("D"), owner);
    }
}
