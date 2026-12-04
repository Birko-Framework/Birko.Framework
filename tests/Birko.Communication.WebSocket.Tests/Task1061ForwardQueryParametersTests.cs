using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;
using Birko.Communication.WebSocket.Proxy;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Birko.Communication.WebSocket.Tests;

/// <summary>
/// TASK-1061, for DraCode TASK-140. A reconnecting browser resumes its Dragon session with <c>?sessionId=</c>, and the
/// proxy's upstream URI was fixed per endpoint, so only the credential could reach it. <see
/// cref="WebSocketProxyOptions.ForwardQueryParameters"/> names the client's query parameters that are passed on.
/// </summary>
public class Task1061ForwardQueryParametersTests : IAsyncLifetime
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly List<WebApplication> _apps = new();
    private Dictionary<string, string[]> _upstreamQuery = new();
    private Uri _upstreamBase = null!;

    public async Task InitializeAsync()
    {
        _upstreamBase = await StartAsync(app => app.Map("/ws", async (HttpContext context) =>
        {
            _upstreamQuery = context.Request.Query.ToDictionary(q => q.Key, q => q.Value.Select(v => v ?? "").ToArray());
            using var socket = await context.WebSockets.AcceptWebSocketAsync();
            await socket.ReceiveAsync(new ArraySegment<byte>(new byte[1024]), CancellationToken.None);
        }));
    }

    public async Task DisposeAsync()
    {
        foreach (var app in _apps)
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }
    }

    private async Task<Uri> StartAsync(Action<WebApplication> map)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var app = builder.Build();
        app.UseWebSockets();
        map(app);
        await app.StartAsync();
        _apps.Add(app);
        return new Uri(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First());
    }

    private static Uri Ws(Uri http, string path, string query = "") => new UriBuilder(http) { Scheme = "ws", Path = path, Query = query }.Uri;

    private async Task ConnectThroughProxyAsync(string upstreamQuery, string clientQuery, Action<WebSocketProxyOptions> configure)
    {
        var proxyBase = await StartAsync(app => app.MapWebSocketProxy("/proxy", Ws(_upstreamBase, "/ws", upstreamQuery), configure));
        using var client = new ClientWebSocket();
        await client.ConnectAsync(Ws(proxyBase, "/proxy", clientQuery), CancellationToken.None).WaitAsync(Timeout);
        await client.CloseAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None).WaitAsync(Timeout);
    }

    [Fact]
    public async Task NamedParameter_ArrivesEscaped_UnnamedAndEmptyOnesDoNot_BesideTheCredentialAndTheUpstreamQuery()
    {
        const string awkward = "a&b=c d+e/?#%é";

        await ConnectThroughProxyAsync("room=7",
            $"token=t0k&sessionId={Uri.EscapeDataString(awkward)}&other=x&empty=",
            o =>
            {
                o.Credential = c => c.Request.Query["token"];
                o.CredentialTransport = WebSocketProxyCredentialTransport.QueryString;
                o.ForwardQueryParameters.Add("sessionId");
                o.ForwardQueryParameters.Add("empty");
                o.ForwardQueryParameters.Add("absent");
            });

        _upstreamQuery.Should().BeEquivalentTo(new Dictionary<string, string[]>
        {
            ["room"] = new[] { "7" },
            ["token"] = new[] { "t0k" },
            ["sessionId"] = new[] { awkward },
        }, "'other' is not named, 'empty' is empty and 'absent' is absent; an unescaped '&' or '=' would split the value");
    }

    [Fact]
    public async Task NothingIsForwarded_ByDefault()
    {
        await ConnectThroughProxyAsync("", "sessionId=s1", _ => { });

        _upstreamQuery.Should().BeEmpty();
    }

    [Fact]
    public async Task EveryNonEmptyValue_OfARepeatedParameter_IsForwarded_InOrder()
    {
        await ConnectThroughProxyAsync("", "tag=a&tag=&tag=b", o => o.ForwardQueryParameters.Add("tag"));

        _upstreamQuery["tag"].Should().Equal("a", "b");
    }

    [Fact]
    public async Task ForwardedParameters_ReachTheUpstream_WithTheHeaderCredentialToo()
    {
        await ConnectThroughProxyAsync("", "sessionId=s1&token=client", o =>
        {
            o.Credential = _ => "s3cret";
            o.ForwardQueryParameters.Add("sessionId");
            o.ForwardQueryParameters.Add("token");
        });

        _upstreamQuery.Should().BeEquivalentTo(new Dictionary<string, string[]>
        {
            ["sessionId"] = new[] { "s1" },
            ["token"] = new[] { "client" },
        }, "under the Header transport the credential is not in the query, so a parameter of that name is just a parameter");
    }

    [Theory]
    [InlineData("token")]
    [InlineData("TOKEN")]
    public void ForwardingTheCredentialParameter_UnderTheQueryStringTransport_IsRefused(string name)
    {
        var map = () => WebApplication.CreateSlimBuilder().Build().MapWebSocketProxy("/proxy", new Uri("ws://h/ws"), o =>
        {
            o.CredentialTransport = WebSocketProxyCredentialTransport.QueryString;
            o.ForwardQueryParameters.Add(name);
        });

        map.Should().Throw<ArgumentException>()
            .Which.Message.Should().Contain("token", "a client must not be able to send a second credential upstream");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void ABlankName_IsRefused(string name)
    {
        var map = () => WebApplication.CreateSlimBuilder().Build().MapWebSocketProxy("/proxy", new Uri("ws://h/ws"),
            o => o.ForwardQueryParameters.Add(name));

        map.Should().Throw<ArgumentException>();
    }
}
