using Birko.Security.OAuth.Server.Endpoints.DeviceAuthorization;
using Birko.Security.OAuth.Server.Endpoints.Token;
using Birko.Security.OAuth.Server.Models;
using FluentAssertions;
using Xunit;

namespace Birko.Security.OAuth.Server.Tests;

/// <summary>
/// TASK-1148: a device code is decided once and redeemed once, and an approval narrows its scope to what the approving
/// user holds, so the device's tokens (the refresh token included) never carry more.
/// </summary>
public class Task1148DeviceCodeTests
{
    private static async Task<(TestServer Fixture, DeviceAuthorizationResponse Started)> StartAsync(string scope = "read write")
    {
        var fixture = new TestServer();
        fixture.RegisterConfidentialClient("c1", "s1", OAuthGrantTypes.DeviceCode, OAuthGrantTypes.RefreshToken);
        var started = await fixture.Server.DeviceAuthorization.HandleAsync(new DeviceAuthorizationRequest { ClientId = "c1", Scope = scope });
        return (fixture, started);
    }

    private static TokenRequest Poll(DeviceAuthorizationResponse started) => new()
    {
        GrantType = OAuthGrantTypes.DeviceCode, ClientId = "c1", ClientSecret = "s1", DeviceCode = started.DeviceCode,
    };

    [Fact]
    public async Task An_approved_code_gives_tokens_once()
    {
        var (fixture, started) = await StartAsync();
        await fixture.Server.DeviceAuthorization.ApproveAsync(started.UserCode, "u", true, new[] { "read", "write" });

        (await fixture.Server.Token.HandleAsync(Poll(started))).AccessToken.Should().NotBeNullOrEmpty();
        fixture.Clock.Advance(TimeSpan.FromSeconds(6));

        (await FluentActions.Awaiting(() => fixture.Server.Token.HandleAsync(Poll(started))).Should().ThrowAsync<OAuthServerException>())
            .Which.ErrorCode.Should().Be(OAuthErrorCodes.InvalidGrant);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task A_decided_code_cannot_be_decided_again(bool first, bool second)
    {
        var (fixture, started) = await StartAsync();
        await fixture.Server.DeviceAuthorization.ApproveAsync(started.UserCode, "u", first, new[] { "read" });

        (await FluentActions.Awaiting(() => fixture.Server.DeviceAuthorization.ApproveAsync(started.UserCode, "other", second, new[] { "read", "write" }))
            .Should().ThrowAsync<OAuthServerException>()).Which.ErrorCode.Should().Be(OAuthErrorCodes.InvalidGrant);
        var stored = await fixture.Devices.GetByUserCodeAsync(started.UserCode);
        stored!.UserId.Should().Be(first ? "u" : null);
    }

    [Fact]
    public async Task A_redeemed_code_cannot_be_approved_again()
    {
        var (fixture, started) = await StartAsync();
        await fixture.Server.DeviceAuthorization.ApproveAsync(started.UserCode, "u", true, new[] { "read" });
        await fixture.Server.Token.HandleAsync(Poll(started));

        (await FluentActions.Awaiting(() => fixture.Server.DeviceAuthorization.ApproveAsync(started.UserCode, "u", true, new[] { "read" }))
            .Should().ThrowAsync<OAuthServerException>()).Which.ErrorCode.Should().Be(OAuthErrorCodes.InvalidGrant);
        (await fixture.Devices.GetByUserCodeAsync(started.UserCode))!.Status.Should().Be(DeviceCodeStatus.Redeemed);
    }

    [Fact]
    public async Task The_tokens_carry_only_the_scopes_the_approver_holds_refresh_included()
    {
        var (fixture, started) = await StartAsync("read write");
        await fixture.Server.DeviceAuthorization.ApproveAsync(started.UserCode, "u", true, new[] { "read", "admin" });

        var issued = await fixture.Server.Token.HandleAsync(Poll(started));
        issued.Scope.Should().Be("read", "the approver does not hold write");

        var refreshed = await fixture.Server.Token.HandleAsync(new TokenRequest
        {
            GrantType = OAuthGrantTypes.RefreshToken, ClientId = "c1", ClientSecret = "s1", RefreshToken = issued.RefreshToken,
        });
        refreshed.Scope.Should().Be("read");
    }

    [Fact]
    public async Task An_approver_holding_none_of_the_scopes_cannot_approve()
    {
        var (fixture, started) = await StartAsync("read write");

        (await FluentActions.Awaiting(() => fixture.Server.DeviceAuthorization.ApproveAsync(started.UserCode, "u", true, Array.Empty<string>()))
            .Should().ThrowAsync<OAuthServerException>()).Which.ErrorCode.Should().Be(OAuthErrorCodes.AccessDenied);
        (await fixture.Devices.GetByUserCodeAsync(started.UserCode))!.Status.Should().Be(DeviceCodeStatus.Pending);
    }

    [Fact]
    public async Task Approving_without_the_approvers_scopes_is_refused_and_denying_needs_none()
    {
        var (fixture, started) = await StartAsync();

        await FluentActions.Awaiting(() => fixture.Server.DeviceAuthorization.ApproveAsync(started.UserCode, "u", true, null))
            .Should().ThrowAsync<ArgumentNullException>();
        await fixture.Server.DeviceAuthorization.ApproveAsync(started.UserCode, "u", false, null);
        (await fixture.Devices.GetByUserCodeAsync(started.UserCode))!.Status.Should().Be(DeviceCodeStatus.Denied);
    }
}
