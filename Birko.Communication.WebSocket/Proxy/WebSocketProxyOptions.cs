using Microsoft.AspNetCore.Http;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.WebSockets;
using System.Text;

namespace Birko.Communication.WebSocket.Proxy
{
    /// <summary>How <see cref="WebSocketProxyOptions.Credential"/> reaches the upstream.</summary>
    public enum WebSocketProxyCredentialTransport
    {
        /// <summary>A request header on the upstream handshake (default) — never written to an access log as part of a URL.</summary>
        Header,

        /// <summary>A URL-encoded query parameter, for upstreams that only read one (Birko's static-token gate reads <c>?token=</c>).</summary>
        QueryString
    }

    /// <summary>Configuration of one <see cref="WebSocketProxyEndpointExtensions.MapWebSocketProxy"/> endpoint.</summary>
    public sealed class WebSocketProxyOptions
    {
        /// <param name="upstream">Absolute <c>ws</c>/<c>wss</c> URI; <c>http</c>/<c>https</c> are taken as <c>ws</c>/<c>wss</c>.</param>
        public WebSocketProxyOptions(Uri upstream)
        {
            if (upstream == null) throw new ArgumentNullException(nameof(upstream));
            if (!upstream.IsAbsoluteUri) throw new ArgumentException("The upstream must be an absolute URI.", nameof(upstream));

            var scheme = upstream.Scheme.ToLowerInvariant() switch
            {
                "ws" or "http" => "ws",
                "wss" or "https" => "wss",
                _ => throw new ArgumentException($"The upstream scheme '{upstream.Scheme}' is not ws, wss, http or https.", nameof(upstream))
            };

            Upstream = scheme == upstream.Scheme.ToLowerInvariant()
                ? upstream
                : new UriBuilder(upstream) { Scheme = scheme, Port = upstream.IsDefaultPort ? -1 : upstream.Port }.Uri;
        }

        /// <summary>The upstream WebSocket URI, with its scheme normalised to <c>ws</c>/<c>wss</c>.</summary>
        public Uri Upstream { get; }

        /// <summary>
        /// The credential to present upstream for this request, or null / empty for none. Default: none. Note what a
        /// constant here means — every client allowed through this endpoint acts upstream with that credential, so
        /// gate the endpoint itself (<c>.RequireAuthorization()</c>) accordingly.
        /// </summary>
        public Func<HttpContext, string?>? Credential { get; set; }

        public WebSocketProxyCredentialTransport CredentialTransport { get; set; } = WebSocketProxyCredentialTransport.Header;

        /// <summary>Header carrying the credential under <see cref="WebSocketProxyCredentialTransport.Header"/>.</summary>
        public string CredentialHeaderName { get; set; } = "Authorization";

        /// <summary>Prefix written before the credential in the header (<c>Bearer</c>); null or empty sends the bare value.</summary>
        public string? CredentialHeaderScheme { get; set; } = "Bearer";

        /// <summary>Query parameter carrying the credential under <see cref="WebSocketProxyCredentialTransport.QueryString"/>.</summary>
        public string CredentialQueryParameter { get; set; } = "token";

        /// <summary>
        /// Query parameters of the client's request passed on to the upstream (TASK-1061), e.g. a session id a reconnecting
        /// client resumes with. Empty by default: nothing of the client's query is forwarded. Each named parameter's non-empty
        /// values are appended, URI-escaped, after the upstream URI's own query; an absent or empty one is left out. Under the
        /// QueryString transport a name equal to <see cref="CredentialQueryParameter"/> is refused, so a client cannot send a
        /// second credential upstream.
        /// </summary>
        public ICollection<string> ForwardQueryParameters { get; } = new List<string>();

        /// <summary>
        /// UNSAFE: accept any upstream TLS certificate — expired, self-signed, or issued for another host — which leaves the
        /// upstream connection open to interception. Off by default; meant for a local development certificate only.
        /// </summary>
        public bool DangerousAcceptAnyServerCertificate { get; set; }

        /// <summary>Further configuration of the upstream client (sub-protocols, keep-alive, proxy); runs last.</summary>
        public Action<ClientWebSocketOptions>? ConfigureClient { get; set; }

        /// <summary>How long a relayed close waits for the other side's acknowledgement before both sockets are aborted.</summary>
        public TimeSpan CloseTimeout { get; set; } = TimeSpan.FromSeconds(5);

        /// <summary>Receive buffer per direction. Frames are relayed as they arrive, so this bounds memory per connection.</summary>
        public int BufferSize { get; set; } = 16 * 1024;

        internal void Validate()
        {
            if (BufferSize <= 0) throw new ArgumentOutOfRangeException(nameof(BufferSize), BufferSize, "Must be positive.");
            if (CloseTimeout <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(CloseTimeout), CloseTimeout, "Must be positive.");
            if (CredentialTransport == WebSocketProxyCredentialTransport.Header && string.IsNullOrWhiteSpace(CredentialHeaderName))
                throw new ArgumentException("CredentialHeaderName is required for the Header transport.", nameof(CredentialHeaderName));
            if (CredentialTransport == WebSocketProxyCredentialTransport.QueryString && string.IsNullOrWhiteSpace(CredentialQueryParameter))
                throw new ArgumentException("CredentialQueryParameter is required for the QueryString transport.", nameof(CredentialQueryParameter));
            foreach (var name in ForwardQueryParameters)
            {
                if (string.IsNullOrWhiteSpace(name))
                    throw new ArgumentException("A forwarded query parameter needs a name.", nameof(ForwardQueryParameters));
                // Case-insensitive, as ASP.NET reads a query: "TOKEN" would reach an upstream reading "token" just the same.
                if (CredentialTransport == WebSocketProxyCredentialTransport.QueryString
                    && string.Equals(name, CredentialQueryParameter, StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException(
                        $"'{name}' is the credential's query parameter ({nameof(CredentialQueryParameter)} = '{CredentialQueryParameter}') and cannot also be forwarded from the client.",
                        nameof(ForwardQueryParameters));
            }
        }

        /// <summary>
        /// The URI to connect to for a request presenting <paramref name="credential"/>: the upstream's own query, then the
        /// <see cref="ForwardQueryParameters"/> taken from <paramref name="clientQuery"/>, then a QueryString credential.
        /// </summary>
        internal Uri BuildUpstreamUri(string? credential, IQueryCollection? clientQuery = null)
        {
            var query = new StringBuilder(Upstream.Query.TrimStart('?'));
            void Append(string name, string value)
            {
                if (query.Length > 0) query.Append('&');
                query.Append(Uri.EscapeDataString(name)).Append('=').Append(Uri.EscapeDataString(value));
            }

            if (clientQuery != null)
            {
                foreach (var name in ForwardQueryParameters.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    foreach (var value in clientQuery[name])
                    {
                        if (!string.IsNullOrEmpty(value)) Append(name, value);
                    }
                }
            }

            if (!string.IsNullOrEmpty(credential) && CredentialTransport == WebSocketProxyCredentialTransport.QueryString)
            {
                Append(CredentialQueryParameter, credential);
            }

            if (query.ToString() == Upstream.Query.TrimStart('?')) return Upstream;
            return new UriBuilder(Upstream) { Port = Upstream.IsDefaultPort ? -1 : Upstream.Port, Query = query.ToString() }.Uri;
        }

        /// <summary>Applies the certificate policy, the header credential and <see cref="ConfigureClient"/> to an upstream client.</summary>
        internal void ConfigureUpstream(ClientWebSocketOptions options, string? credential)
        {
            if (DangerousAcceptAnyServerCertificate)
            {
                options.RemoteCertificateValidationCallback = (_, _, _, _) => true;
            }

            if (!string.IsNullOrEmpty(credential) && CredentialTransport == WebSocketProxyCredentialTransport.Header)
            {
                options.SetRequestHeader(CredentialHeaderName,
                    string.IsNullOrEmpty(CredentialHeaderScheme) ? credential : CredentialHeaderScheme + " " + credential);
            }

            ConfigureClient?.Invoke(options);
        }
    }
}
