using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;

namespace Birko.Security.AspNetCore;

/// <summary>
/// Resolves the current user from HttpContext JWT claims.
/// Claim names are configurable via <see cref="ClaimMappingOptions"/>.
/// </summary>
public sealed class ClaimsCurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ClaimMappingOptions _options;
    private readonly BirkoSecurityOptions? _security;

    /// <param name="security">Its <see cref="BirkoSecurityOptions.WildcardPermissionEnabled"/> is applied to
    /// <see cref="Permissions"/> (SH-L217); <c>AddBirkoSecurity</c> registers it.</param>
    public ClaimsCurrentUser(IHttpContextAccessor httpContextAccessor, ClaimMappingOptions options, BirkoSecurityOptions? security = null)
    {
        _httpContextAccessor = httpContextAccessor;
        _options = options;
        _security = security;
    }

    private ClaimsPrincipal? Principal => _httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated ?? false;

    public Guid? UserGuid
    {
        get
        {
            var claim = Principal?.FindFirstValue(_options.UserIdClaim);
            return claim is not null && Guid.TryParse(claim, out var id) ? id : null;
        }
    }

    /// <inheritdoc/>
    /// <remarks>Reads <see cref="ClaimMappingOptions.UserIdClaim"/>, the claim <see cref="UserGuid"/> parses (TASK-1035).</remarks>
    public string? Subject => CurrentUserSubject.From(Principal?.FindFirstValue(_options.UserIdClaim), UserGuid);

    public string? Email => Principal?.FindFirstValue(_options.EmailClaim);

    public Guid? TenantGuid
    {
        get
        {
            var claim = Principal?.FindFirstValue(_options.TenantGuidClaim);
            return claim is not null && Guid.TryParse(claim, out var id) ? id : null;
        }
    }

    public IReadOnlySet<string> Roles =>
        Principal?.FindAll(_options.RoleClaim)
            .SelectMany(c => c.Value.Split(ClaimSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .ToHashSet()
        ?? new HashSet<string>();

    // Roles/permissions may be stored either as multiple claims with the same name OR, for JWT
    // compactness, a single claim with a joined value. The producer (TokenServiceAdapter) joins
    // with ';'; older paths used ','. Split on both so callers see discrete values regardless
    // (e.g. `Contains("*")` works for a superadmin + TenantAdmin combo joined as "*,users:user:read,...").
    public IReadOnlySet<string> Permissions => WildcardPermission.Apply(
        Principal?.FindAll(_options.PermissionClaim)
            .SelectMany(c => c.Value.Split(_options.SplitsPermissionsOnSpace ? ScopeSeparators : ClaimSeparators,
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .ToHashSet()
        ?? new HashSet<string>(), Principal, _security);

    private static readonly char[] ClaimSeparators = [',', ';'];

    // An OAuth scope is space-delimited (RFC 6749 §3.3); ',' and ';' still work for a joined permission value (TASK-520).
    private static readonly char[] ScopeSeparators = [',', ';', ' '];

    public string? GetClaim(string claimType) => Principal?.FindFirstValue(claimType);
}
