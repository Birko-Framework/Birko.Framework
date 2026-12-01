using System;

namespace Birko.Security.AspNetCore;

/// <summary>The one producer of <see cref="ICurrentUser.Subject"/>'s value for the claims-based users (TASK-1035).</summary>
internal static class CurrentUserSubject
{
    /// <summary>
    /// The subject from the user-id claim's raw value, unchanged when non-empty (an owner stored raw, as DraCode stores
    /// it, must match exactly), else <paramref name="userGuid"/> in <c>"D"</c> form, else null.
    /// </summary>
    public static string? From(string? claim, Guid? userGuid)
        => !string.IsNullOrEmpty(claim) ? claim : userGuid?.ToString("D");
}
