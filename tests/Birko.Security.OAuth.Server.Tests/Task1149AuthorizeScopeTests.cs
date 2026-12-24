using Birko.Security.OAuth.Server.Endpoints.Authorize;
using Birko.Security.OAuth.Server.Endpoints.Token;
using Birko.Security.OAuth.Server.Models;
using FluentAssertions;
using Xunit;

namespace Birko.Security.OAuth.Server.Tests;

/// <summary>
/// TASK-1149: an authorization code, and the consent recorded for it, carry only the scopes the signed-in user holds,
/// as a device approval does since TASK-1148; the scope shown for consent is narrowed too, and the refresh token keeps
/// the narrowed scope. The scope used to be the client's allowed scopes and the user's consent alone.
/// </summary>
public class Task1149AuthorizeScopeTests
{
    private static AuthorizeRequest Request(string scope) => new()
    {
        ResponseType = OAuthResponseTypes.Code, ClientId = "c1", RedirectUri = "https://app.test/callback", Scope = scope,
    };

    private static TestServer Fixture()
    {
        var fixture = new TestServer();
        fixture.RegisterConfidentialClient("c1", "s1", OAuthGrantTypes.AuthorizationCode, OAuthGrantTypes.RefreshToken);
        return fixture;
    }

    private static Task<TokenResponse> Exchange(TestServer fixture, string code) => fixture.Server.Token.HandleAsync(new TokenRequest
    {
        GrantType = OAuthGrantTypes.AuthorizationCode, ClientId = "c1", ClientSecret = "s1", Code = code, RedirectUri = "https://app.test/callback",
    });

    [Fact]
    public async Task Consent_narrows_the_code_and_its_tokens_refresh_included()
    {
        var fixture = Fixture();
        var consented = await fixture.Server.Authorize.HandleConsentAsync(Request("read write"), "u", true, new[] { "read" });
        consented.RequestedScope.Should().Be("read");
        (await fixture.Consents.GetAsync("u", "c1"))!.Scope.Should().Be("read", "the consent records only what the user holds");

        var issued = await Exchange(fixture, consented.Code!);
        issued.Scope.Should().Be("read");
        var refreshed = await fixture.Server.Token.HandleAsync(new TokenRequest
        {
            GrantType = OAuthGrantTypes.RefreshToken, ClientId = "c1", ClientSecret = "s1", RefreshToken = issued.RefreshToken,
        });
        refreshed.Scope.Should().Be("read");
    }

    [Fact]
    public async Task A_prior_consent_wider_than_what_the_user_now_holds_issues_only_what_they_hold()
    {
        var fixture = Fixture();
        await fixture.Consents.CreateAsync(new ConsentRecord { UserId = "u", ClientId = "c1", Scope = "read write" });

        var response = await fixture.Server.Authorize.HandleAuthorizeAsync(Request("read write"), "u", new[] { "read" });

        response.RequiresConsent.Should().BeFalse();
        response.RequestedScope.Should().Be("read");
        (await Exchange(fixture, response.Code!)).Scope.Should().Be("read");
    }

    [Fact]
    public async Task The_scope_shown_for_consent_is_narrowed()
        => (await Fixture().Server.Authorize.HandleAuthorizeAsync(Request("read write"), "u", new[] { "write" }))
            .RequestedScope.Should().Be("write");

    [Fact]
    public async Task A_user_holding_none_of_the_scopes_is_refused_on_both_steps()
    {
        var fixture = Fixture();
        (await FluentActions.Awaiting(() => fixture.Server.Authorize.HandleAuthorizeAsync(Request("read write"), "u", Array.Empty<string>()))
            .Should().ThrowAsync<OAuthServerException>()).Which.ErrorCode.Should().Be(OAuthErrorCodes.AccessDenied);
        (await FluentActions.Awaiting(() => fixture.Server.Authorize.HandleConsentAsync(Request("read write"), "u", true, new[] { "admin" }))
            .Should().ThrowAsync<OAuthServerException>()).Which.ErrorCode.Should().Be(OAuthErrorCodes.AccessDenied);
        (await fixture.Consents.GetAsync("u", "c1")).Should().BeNull("nothing was consented to");
    }

    [Fact]
    public async Task The_users_scopes_are_required_except_to_deny()
    {
        var fixture = Fixture();
        await FluentActions.Awaiting(() => fixture.Server.Authorize.HandleAuthorizeAsync(Request("read"), "u", null!))
            .Should().ThrowAsync<ArgumentNullException>();
        await FluentActions.Awaiting(() => fixture.Server.Authorize.HandleConsentAsync(Request("read"), "u", true, null))
            .Should().ThrowAsync<ArgumentNullException>();
        (await FluentActions.Awaiting(() => fixture.Server.Authorize.HandleConsentAsync(Request("read"), "u", false, null))
            .Should().ThrowAsync<OAuthServerException>()).Which.ErrorCode.Should().Be(OAuthErrorCodes.AccessDenied);
    }
}
