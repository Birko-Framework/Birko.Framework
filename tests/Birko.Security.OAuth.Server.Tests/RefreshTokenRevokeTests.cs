using Birko.Security.OAuth.Server.Endpoints.Token;
using FluentAssertions;
using Xunit;

namespace Birko.Security.OAuth.Server.Tests;

/// <summary>
/// TASK-678: <see cref="TokenEndpointHandler.RevokeRefreshTokenAsync"/> ends one session (DraCode's <c>/auth/logout</c>)
/// by the refresh token's plaintext, without signing the person out of their other devices the way
/// <c>RevokeFamilyAsync</c> does, and without the caller copying the server's hash format. The logged-out record is
/// deleted (the user's decision), so a stale copy of the token is an ordinary invalid grant, never a replay.
/// </summary>
public class RefreshTokenRevokeTests
{
    private static TestServer NewServer(bool rotate = true)
    {
        var fixture = new TestServer();
        fixture.Settings.RotateRefreshTokens = rotate;
        fixture.RegisterPublicClient("web", OAuthGrantTypes.RefreshToken);
        fixture.RegisterPublicClient("other", OAuthGrantTypes.RefreshToken);
        return fixture;
    }

    private static Task<TokenResponse> Refresh(TestServer fixture, string clientId, string refreshToken) =>
        fixture.Server.Token.HandleAsync(new TokenRequest
        {
            GrantType = OAuthGrantTypes.RefreshToken,
            ClientId = clientId,
            RefreshToken = refreshToken,
        });

    [Fact]
    public async Task A_logged_out_token_no_longer_refreshes_and_the_same_users_other_session_still_does()
    {
        var fixture = NewServer();
        var laptop = await fixture.Server.Token.IssueForSubjectAsync("web", "github:42");
        var phone = await fixture.Server.Token.IssueForSubjectAsync("web", "github:42");

        (await fixture.Server.Token.RevokeRefreshTokenAsync("web", laptop.RefreshToken!)).Should().BeTrue();

        var act = () => Refresh(fixture, "web", laptop.RefreshToken!);
        (await act.Should().ThrowAsync<OAuthServerException>()).Which.ErrorCode.Should().Be(OAuthErrorCodes.InvalidGrant);

        var refreshed = await Refresh(fixture, "web", phone.RefreshToken!);
        refreshed.AccessToken.Should().NotBeNullOrEmpty("logging out one device leaves the user's other sessions alone");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_stale_copy_of_a_logged_out_token_is_not_a_replay_and_signs_out_nobody_else(bool rotate)
    {
        // Another tab or a refresh timer still holds the laptop's token after the logout. Without rotation clients reuse
        // one token, so this is the common case there.
        var fixture = NewServer(rotate);
        var laptop = await fixture.Server.Token.IssueForSubjectAsync("web", "github:42");
        var phone = await fixture.Server.Token.IssueForSubjectAsync("web", "github:42");
        await fixture.Server.Token.RevokeRefreshTokenAsync("web", laptop.RefreshToken!);

        for (var i = 0; i < 2; i++)
        {
            var stale = () => Refresh(fixture, "web", laptop.RefreshToken!);
            await stale.Should().ThrowAsync<OAuthServerException>();
        }

        (await Refresh(fixture, "web", phone.RefreshToken!)).AccessToken.Should().NotBeNullOrEmpty(
            "the logged-out record is gone, so its token reads as unknown, not as a rotated token replayed (CR-L350)");
    }

    [Fact]
    public async Task Another_clients_token_is_untouched_and_reported_as_nothing_ended()
    {
        var fixture = NewServer();
        var theirs = await fixture.Server.Token.IssueForSubjectAsync("other", "github:42");

        (await fixture.Server.Token.RevokeRefreshTokenAsync("web", theirs.RefreshToken!)).Should().BeFalse();

        (await Refresh(fixture, "other", theirs.RefreshToken!)).AccessToken.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task An_unknown_empty_or_repeated_logout_is_a_no_op_that_reports_false()
    {
        var fixture = NewServer();
        var laptop = await fixture.Server.Token.IssueForSubjectAsync("web", "github:42");
        var phone = await fixture.Server.Token.IssueForSubjectAsync("web", "github:42");

        (await fixture.Server.Token.RevokeRefreshTokenAsync("web", "not-a-token")).Should().BeFalse();
        (await fixture.Server.Token.RevokeRefreshTokenAsync("web", "")).Should().BeFalse();
        (await fixture.Server.Token.RevokeRefreshTokenAsync("web", laptop.RefreshToken!)).Should().BeTrue();
        (await fixture.Server.Token.RevokeRefreshTokenAsync("web", laptop.RefreshToken!)).Should().BeFalse();

        (await Refresh(fixture, "web", phone.RefreshToken!)).AccessToken.Should().NotBeNullOrEmpty(
            "a repeated logout is not a replay: the family is left alone");
    }

    [Fact]
    public async Task Logging_out_with_a_token_a_refresh_already_rotated_reports_false()
    {
        // The session lives on under the successor, which the call cannot find; false tells the host so.
        var fixture = NewServer();
        var issued = await fixture.Server.Token.IssueForSubjectAsync("web", "github:42");
        var rotated = await Refresh(fixture, "web", issued.RefreshToken!);

        (await fixture.Server.Token.RevokeRefreshTokenAsync("web", issued.RefreshToken!)).Should().BeFalse();
        (await fixture.Server.Token.RevokeRefreshTokenAsync("web", rotated.RefreshToken!)).Should().BeTrue(
            "logging out with the current token ends it");
    }

    [Fact]
    public async Task An_expired_token_is_not_revoked_and_reports_false()
    {
        var fixture = NewServer();
        var issued = await fixture.Server.Token.IssueForSubjectAsync("web", "github:42");
        fixture.Clock.Advance(TimeSpan.FromSeconds(fixture.Settings.RefreshTokenLifetimeSeconds + 1));

        (await fixture.Server.Token.RevokeRefreshTokenAsync("web", issued.RefreshToken!)).Should().BeFalse();
    }

    [Fact]
    public async Task A_client_id_is_required()
    {
        var fixture = NewServer();
        var act = () => fixture.Server.Token.RevokeRefreshTokenAsync("", "x");
        await act.Should().ThrowAsync<ArgumentException>();
    }
}
