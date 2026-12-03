using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Birko.Security.Jwt;
using Birko.Security.OAuth.Server.AspNetCore;
using Birko.Security.OAuth.Server.Endpoints.ClientRegistration;
using Birko.Security.OAuth.Server.InMemory.Extensions;
using Birko.Security.OAuth.Server.Stores;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace Birko.Security.OAuth.Server.AspNetCore.Tests;

/// <summary>
/// TASK-1059 (for DraCode's TASK-110) — <see cref="OAuthServerEndpointOptions.OnClientRegistered"/>: called after a client
/// is registered and before the 201, with the registration and the caller; not called on a refused registration; when it
/// throws, no 201 is sent and the client is removed again.
/// </summary>
public class Task1059OnClientRegisteredTests
{
    private sealed class TestAuth(IOptionsMonitor<AuthenticationSchemeOptions> o, ILoggerFactory l, UrlEncoder e)
        : AuthenticationHandler<AuthenticationSchemeOptions>(o, l, e)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Test-User", out var user))
                return Task.FromResult(AuthenticateResult.NoResult());
            var principal = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("sub", user.ToString()) }, "Test"));
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, "Test")));
        }
    }

    private static readonly TokenOptions Tokens = new()
    {
        Secret = "test-secret-test-secret-test-secret-test-secret",
        Issuer = "https://auth.test/",
        Audience = "https://api.test/",
        ExpirationMinutes = 60,
    };

    private static async Task<(IHost Host, HttpClient Http)> StartAsync(
        Func<ClientRegistrationResponse, HttpContext, CancellationToken, Task>? onRegistered)
    {
        var host = await new HostBuilder()
            .ConfigureWebHost(web =>
            {
                web.UseTestServer();
                web.ConfigureServices(services =>
                {
                    services.AddRouting();
                    services.AddAuthentication("Test").AddScheme<AuthenticationSchemeOptions, TestAuth>("Test", null);
                    services.AddAuthorization();
                    services.AddOAuthServerInMemoryStores();
                    services.AddSingleton(sp => new OAuthServer(
                        new OAuthServerSettings { Location = "https://auth.test/", Issuer = "https://auth.test/" },
                        new JwtTokenProvider(Tokens),
                        Tokens,
                        sp.GetRequiredService<IOAuthClientStore>(),
                        sp.GetRequiredService<IAuthorizationCodeStore>(),
                        sp.GetRequiredService<IRefreshTokenStore>(),
                        sp.GetRequiredService<IDeviceCodeStore>(),
                        sp.GetRequiredService<IConsentStore>(),
                        "https://auth.test/device"));
                });
                web.Configure(app =>
                {
                    app.UseRouting();
                    app.UseAuthentication();
                    app.UseAuthorization();
                    app.UseEndpoints(e => e.MapOAuthServer(o =>
                    {
                        o.AllowDynamicRegistration = true;
                        o.OnClientRegistered = onRegistered;
                    }));
                });
            })
            .StartAsync();
        return (host, host.GetTestClient());
    }

    private static HttpRequestMessage Register(object body, string user = "admin-7")
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/register") { Content = JsonContent.Create(body) };
        request.Headers.Add("X-Test-User", user);
        return request;
    }

    private static readonly object App = new
    {
        name = "dracode-key", clientType = "Confidential", allowedGrantTypes = new[] { "client_credentials" }, allowedScopes = new[] { "read" },
    };

    [Fact]
    public async Task The_callback_sees_the_registered_client_and_the_caller_before_the_201()
    {
        string? seenClientId = null, seenSecret = null, seenUser = null;
        bool storedAtCallTime = false;
        IHost? hostRef = null;
        var (host, http) = await StartAsync(async (registered, ctx, ct) =>
        {
            seenClientId = registered.ClientId;
            seenSecret = registered.ClientSecret;
            seenUser = ctx.User.FindFirst("sub")?.Value;
            storedAtCallTime = await hostRef!.Services.GetRequiredService<IOAuthClientStore>().GetByClientIdAsync(registered.ClientId, ct) != null;
        });
        hostRef = host;
        using var owned = host;

        using var request = Register(App);
        var response = await http.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        seenClientId.Should().Be(body.GetProperty("client_id").GetString(), "the callback is given the client the 201 returns");
        seenSecret.Should().Be(body.GetProperty("client_secret").GetString());
        seenUser.Should().Be("admin-7", "the request's principal is the caller, for an owner id");
        storedAtCallTime.Should().BeTrue("the client is registered before the callback runs");
    }

    [Theory]
    [InlineData("malformed body")]
    [InlineData("authorization_code without a redirect_uri")]
    public async Task A_refused_registration_does_not_call_it(string why)
    {
        var calls = 0;
        var (host, http) = await StartAsync((_, _, _) => { calls++; return Task.CompletedTask; });
        using var owned = host;

        using var request = why == "malformed body"
            ? new HttpRequestMessage(HttpMethod.Post, "/register") { Content = new StringContent("not json", Encoding.UTF8, "application/json") }
            // The server's own refusal (ClientRegistrationHandler). An unknown grant type is NOT one: it registers (201),
            // as an extension grant may (measured while writing this test).
            : Register(new { name = "bad", clientType = "Confidential", allowedGrantTypes = new[] { "authorization_code" }, allowedScopes = new[] { "read" } });
        request.Headers.Remove("X-Test-User");
        request.Headers.Add("X-Test-User", "admin-7");
        var response = await http.SendAsync(request);

        ((int)response.StatusCode).Should().BeInRange(400, 499, why);
        calls.Should().Be(0, $"a {why} registers nothing, so there is nothing to record");
    }

    [Fact]
    public async Task A_throwing_callback_sends_no_201_and_leaves_no_client()
    {
        string? registeredId = null;
        var (host, http) = await StartAsync((registered, _, _) =>
        {
            registeredId = registered.ClientId;
            throw new InvalidOperationException("the owner could not be recorded");
        });
        using var owned = host;

        HttpStatusCode? status = null;
        try
        {
            using var request = Register(App);
            status = (await http.SendAsync(request)).StatusCode;
        }
        catch (InvalidOperationException)
        {
            // TestServer may rethrow an unhandled exception to the caller rather than answer 500; either way, no 201.
        }

        status.Should().NotBe(HttpStatusCode.Created);
        registeredId.Should().NotBeNull("the callback ran after the client was registered");
        (await host.Services.GetRequiredService<IOAuthClientStore>().GetByClientIdAsync(registeredId!))
            .Should().BeNull("a client the app failed to record is removed again");
    }

    [Fact]
    public async Task Without_a_callback_registration_is_unchanged()
    {
        var (host, http) = await StartAsync(null);
        using var owned = host;

        using var request = Register(App);
        (await http.SendAsync(request)).StatusCode.Should().Be(HttpStatusCode.Created);
    }
}
