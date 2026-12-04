using Birko.AI.Models;
using Birko.AI.Tools;
using Birko.Communication.OAuth;
using System.Text;
using System.Text.Json;

namespace Birko.AI.Providers
{
    public class GitHubCopilotProvider : LlmProviderBase
    {
        private readonly HttpClient _httpClient;
        private readonly string _model;
        private readonly string _baseUrl;
        private readonly IOAuthClient _oauthClient;
        private OAuthToken? _currentToken;

        // The GitHub Copilot chat-completions endpoint requires these editor headers on every
        // request (both streaming and non-streaming) or it rejects the call — CR-H005.
        private const string EditorVersion = "vscode/1.96.0";
        private const string EditorPluginVersion = "copilot-chat/0.23.2";

        public override string Name => "GitHub Copilot";

        protected override string? RequestModel => _model;

        /// <summary>
        /// Creates a GitHub Copilot provider using a pre-configured IOAuthClient.
        /// Use GitHubOAuthProvider.CreateDeviceFlowClient() from Birko.Communication.OAuth.Providers.
        /// </summary>
        public GitHubCopilotProvider(
            IOAuthClient oauthClient,
            string model = "gpt-4o",
            string baseUrl = "https://api.githubcopilot.com/chat/completions",
            HttpMessageHandler? handler = null)
        {
            _oauthClient = oauthClient ?? throw new ArgumentNullException(nameof(oauthClient));
            _model = model;
            _baseUrl = baseUrl;
            // handler is a test seam (inject a fake HttpMessageHandler); production callers omit it.
            _httpClient = new HttpClient(handler ?? new HttpClientHandler());
        }

        protected override async Task<LlmResponse> SendMessageCoreAsync(List<Message> messages, List<Tool> tools, string systemPrompt, CancellationToken cancellationToken)
        {
            try
            {
                // TASK-716: inside the try, so a failed sign-in is an error reply; it was thrown to the caller (measured).
                if (!await EnsureAuthenticatedAsync(cancellationToken))
                    return NotConfigured();

                var payload = new
                {
                    model = _model,
                    messages = BuildOpenAiStyleMessages(messages, systemPrompt),
                    tools = BuildOpenAiStyleTools(tools),
                    max_tokens = 16384
                };

                var json = JsonSerializer.Serialize(payload);

                var (response, responseJson) = await SendWithRetryAsync(
                    _httpClient,
                    () => CreateRequest(json),
                    Name,
                    cancellationToken);

                if (response == null || responseJson == null)
                    return LlmResponse.Error("GitHub Copilot: No response received");

                // Handle 401 — refresh token and retry once
                if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                {
                    _currentToken = await _oauthClient.RefreshTokenAsync();
                    (response, responseJson) = await SendWithRetryAsync(
                        _httpClient,
                        () => CreateRequest(json),
                        Name,
                        cancellationToken);
                }

                if (response == null || responseJson == null || !response.IsSuccessStatusCode)
                {
                    var errorDetail = responseJson != null ? (ExtractErrorFromResponseBody(responseJson) ?? responseJson) : "No response";
                    var errorMsg = $"GitHub Copilot API Error ({response?.StatusCode}): {errorDetail}";
                    SendMessage("error", errorMsg);
                    return LlmResponse.Error(errorMsg, response == null ? LlmFailure.Unknown : ClassifyResponse(response, responseJson));
                }

                return ParseOpenAiStyleResponse(responseJson, MessageCallback);
            }
            catch (Exception ex) when (!IsCallerCancellation(ex, cancellationToken))
            {
                var errorMsg = $"Error calling GitHub Copilot API: {ex.Message}";
                SendMessage("error", errorMsg);
                return LlmResponse.Error(errorMsg, ClassifyException(ex));
            }
        }

        /// <summary>
        /// Builds a Copilot chat-completions request with the Authorization and required
        /// Editor-Version / Editor-Plugin-Version headers. Shared by the streaming and
        /// non-streaming paths so neither can drift (CR-H005).
        /// </summary>
        private HttpRequestMessage CreateRequest(string json)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, _baseUrl);
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _currentToken!.AccessToken);
            request.Headers.Add("Editor-Version", EditorVersion);
            request.Headers.Add("Editor-Plugin-Version", EditorPluginVersion);
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");
            return request;
        }

        private async Task<bool> EnsureAuthenticatedAsync(CancellationToken cancellationToken)
        {
            if (_currentToken == null || _currentToken.IsExpiredWithBuffer(60))
                _currentToken = await _oauthClient.GetTokenAsync(cancellationToken);

            return _currentToken != null;
        }

        protected override bool IsConfigured() => !string.IsNullOrWhiteSpace(_model);

        protected override async Task<LlmStreamingResponse> SendMessageStreamingCoreAsync(List<Message> messages, List<Tool> tools, string systemPrompt, CancellationToken cancellationToken)
        {
            if (!IsConfigured())
            {
                return new LlmStreamingResponse
                {
                    GetStreamAsync = () => Task.FromException<IAsyncEnumerable<string>>(
                        new InvalidOperationException("GitHub Copilot provider is not configured")),
                    Error = "Not configured"
                };
            }

            bool authenticated;
            try
            {
                authenticated = await EnsureAuthenticatedAsync(cancellationToken);
            }
            catch (Exception ex) when (!IsCallerCancellation(ex, cancellationToken))
            {
                // TASK-716: a failed sign-in is a streaming failure, not an exception (measured: it was thrown).
                var errorMsg = $"GitHub Copilot sign-in failed: {ex.Message}";
                SendMessage("error", errorMsg);
                return StreamingFailure(errorMsg, ClassifyException(ex));
            }

            if (!authenticated)
            {
                return new LlmStreamingResponse
                {
                    GetStreamAsync = () => Task.FromException<IAsyncEnumerable<string>>(
                        new InvalidOperationException("Failed to authenticate with GitHub Copilot")),
                    Error = "Authentication failed"
                };
            }

            try
            {
                var payload = new
                {
                    model = _model,
                    messages = BuildOpenAiStyleMessages(messages, systemPrompt),
                    tools = BuildOpenAiStyleTools(tools),
                    max_tokens = 4096,
                    stream = true
                };
                var json = JsonSerializer.Serialize(payload);

                var (response, failure) = await ConnectStreamingAsync(
                    _httpClient,
                    () => CreateRequest(json),
                    Name,
                    cancellationToken);

                // Handle 401 — refresh token and retry once (parity with the non-streaming path). The streaming connect
                // returns no response for a non-success status, so the 401 is read from its classification: the
                // former `response is { StatusCode: Unauthorized }` could never match, and the refresh never ran.
                if (failure?.Kind == LlmFailureKind.Unauthorized)
                {
                    _currentToken = await _oauthClient.RefreshTokenAsync();
                    (response, failure) = await ConnectStreamingAsync(
                        _httpClient,
                        () => CreateRequest(json),
                        Name,
                        cancellationToken);
                }

                if (response == null)
                {
                    return StreamingFailure("Failed to connect to GitHub Copilot API after retries", failure ?? LlmFailure.Unknown);
                }

                var streamingResponse = new LlmStreamingResponse
                {
                    IsComplete = false,
                    GetStreamAsync = null!
                };
                streamingResponse.Resource = response;

                streamingResponse.GetStreamAsync = async () =>
                {
                    var stream = await response.Content.ReadAsStreamAsync();
                    var sseStream = ParseSseStream(stream, cancellationToken);
                    return ParseOpenAiStreamChunksWithToolCapture(sseStream, streamingResponse, cancellationToken);
                };

                return streamingResponse;
            }
            catch (Exception ex) when (!IsCallerCancellation(ex, cancellationToken))
            {
                SendMessage("error", $"Error calling GitHub Copilot streaming API: {ex.Message}");
                return StreamingFailure(ex.Message, ClassifyException(ex));
            }
        }
    }
}
