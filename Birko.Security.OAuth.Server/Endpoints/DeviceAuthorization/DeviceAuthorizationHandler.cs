using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Birko.Security.OAuth.Server.Internal;
using Birko.Security.OAuth.Server.Models;
using Birko.Security.OAuth.Server.Stores;
using Birko.Time;

namespace Birko.Security.OAuth.Server.Endpoints.DeviceAuthorization;

/// <summary>
/// Handles the RFC 8628 /device_authorization endpoint plus the helper API used by
/// the consent UI to mark a user_code as authorized or denied.
/// </summary>
public class DeviceAuthorizationHandler
{
    private readonly OAuthServerSettings _settings;
    private readonly IOAuthClientStore _clients;
    private readonly IDeviceCodeStore _devices;
    private readonly IDateTimeProvider _clock;
    private readonly string _verificationUri;

    public DeviceAuthorizationHandler(
        OAuthServerSettings settings,
        IOAuthClientStore clients,
        IDeviceCodeStore devices,
        string verificationUri,
        IDateTimeProvider? clock = null)
    {
        _settings = settings;
        _clients = clients;
        _devices = devices;
        _verificationUri = verificationUri ?? throw new ArgumentNullException(nameof(verificationUri));
        _clock = clock ?? new SystemDateTimeProvider();
    }

    /// <summary>Issues a new device_code + user_code pair for the client.</summary>
    public async Task<DeviceAuthorizationResponse> HandleAsync(DeviceAuthorizationRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(request.ClientId))
            throw new OAuthServerException(OAuthErrorCodes.InvalidRequest, "client_id is required.");

        var client = await _clients.GetByClientIdAsync(request.ClientId, ct).ConfigureAwait(false);
        if (client == null || !client.IsEnabled)
            throw new OAuthServerException(OAuthErrorCodes.InvalidClient, "Unknown or disabled client.");
        if (!client.AllowedGrantTypes.Contains(OAuthGrantTypes.DeviceCode))
            throw new OAuthServerException(OAuthErrorCodes.UnauthorizedClient, "Client is not authorized for the device-code grant.");

        var scope = ScopeUtil.NarrowScope(request.Scope, client.AllowedScopes, _settings.SupportedScopes);

        var deviceCode = RandomStringGenerator.Base64Url(32);
        var userCode = RandomStringGenerator.UserCode(8);

        await _devices.CreateAsync(new DeviceCodeRecord
        {
            DeviceCode = deviceCode,
            UserCode = userCode,
            ClientId = client.ClientId,
            Scope = scope,
            ExpiresAt = _clock.UtcNow.AddSeconds(_settings.DeviceCodeLifetimeSeconds),
            Status = DeviceCodeStatus.Pending
        }, ct: ct).ConfigureAwait(false);

        return new DeviceAuthorizationResponse
        {
            DeviceCode = deviceCode,
            UserCode = userCode,
            VerificationUri = _verificationUri,
            VerificationUriComplete = $"{_verificationUri}?user_code={Uri.EscapeDataString(userCode)}",
            ExpiresIn = _settings.DeviceCodeLifetimeSeconds,
            Interval = _settings.DeviceCodePollingIntervalSeconds
        };
    }

    /// <summary>Called by the consent UI once the user has entered a user_code and clicked Allow/Deny.</summary>
    /// <param name="userCode">The code the user typed.</param>
    /// <param name="userId">The approving user; becomes the token's <c>sub</c>.</param>
    /// <param name="approved">Allow (true) or deny (false).</param>
    /// <param name="approverScopes">
    /// The scopes the approving user holds. On approval the code's scope is narrowed to them, so the device's tokens (the
    /// refresh token included) never carry a scope its approver does not hold. Required to approve; ignored on denial.
    /// </param>
    /// <param name="ct">Cancellation.</param>
    /// <remarks>
    /// TASK-1148: a code is decided once, from <see cref="DeviceCodeStatus.Pending"/> only, so an approved, denied or
    /// redeemed code cannot be decided again; and an approval narrows the scope to the approver's. The scope used to be
    /// the client's allowed scopes alone, whoever approved.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Approving with <paramref name="approverScopes"/> null.</exception>
    public async Task ApproveAsync(string userCode, string userId, bool approved, IEnumerable<string>? approverScopes,
        CancellationToken ct = default)
    {
        if (approved && approverScopes == null)
            throw new ArgumentNullException(nameof(approverScopes),
                "Approving a device code needs the scopes the approving user holds; its tokens are narrowed to them.");

        var device = await _devices.GetByUserCodeAsync(userCode, ct).ConfigureAwait(false)
            ?? throw new OAuthServerException(OAuthErrorCodes.InvalidGrant, "Unknown user_code.");

        if (device.ExpiresAt <= _clock.UtcNow)
            throw new OAuthServerException(OAuthErrorCodes.ExpiredToken, "Device code has expired.");
        if (device.Status != DeviceCodeStatus.Pending)
            throw new OAuthServerException(OAuthErrorCodes.InvalidGrant, "Device code has already been decided.");

        var scope = device.Scope;
        if (approved)
        {
            var held = new HashSet<string>(approverScopes!, StringComparer.Ordinal);
            var requested = device.Scope.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            scope = string.Join(' ', requested.Where(held.Contains));
            if (requested.Length > 0 && scope.Length == 0)
                throw new OAuthServerException(OAuthErrorCodes.AccessDenied, "The approving user holds none of the requested scopes.");
        }

        var decided = await _devices.TryUpdateIfStatusAsync(device, DeviceCodeStatus.Pending, d =>
        {
            d.Status = approved ? DeviceCodeStatus.Authorized : DeviceCodeStatus.Denied;
            d.UserId = approved ? userId : null;
            d.Scope = scope;
        }, ct).ConfigureAwait(false);
        if (!decided)
            throw new OAuthServerException(OAuthErrorCodes.InvalidGrant, "Device code has already been decided.");
    }

}
