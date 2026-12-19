using Birko.AI.Models;
using Birko.AI.Tools;
using System.Text;
using System.Text.Json;

namespace Birko.AI.Providers
{
    public class ClaudeProvider : LlmProviderBase
    {
        private readonly HttpClient _httpClient;
        private readonly string _apiKey;
        private readonly string _model;
        private readonly string? _baseUrl;

        public override string Name => "Claude";

        protected override string? RequestModel => _model;

        public ClaudeProvider(string apiKey, string model, string baseUrl = "https://api.anthropic.com/v1/messages", HttpMessageHandler? handler = null)
        {
            _apiKey = apiKey;
            _model = model;
            _baseUrl = baseUrl;
            // handler is a test seam (inject a fake HttpMessageHandler); production callers omit it.
            _httpClient = new HttpClient(handler ?? new HttpClientHandler());
            _httpClient.DefaultRequestHeaders.Add("x-api-key", apiKey);
            _httpClient.DefaultRequestHeaders.Add("anthropic-version", "2023-06-01");
        }

        protected override async Task<LlmResponse> SendMessageCoreAsync(List<Message> messages, List<Tool> tools, string systemPrompt, CancellationToken cancellationToken)
        {
            if (!IsConfigured()) return NotConfigured();

            try
            {
                var payload = BuildRequestPayload(messages, tools, systemPrompt, _model);
                var json = JsonSerializer.Serialize(payload);

                // Use retry logic for transient failures
                var (response, responseJson) = await SendWithRetryAsync(
                    _httpClient,
                    () =>
                    {
                        var request = new HttpRequestMessage(HttpMethod.Post, _baseUrl);
                        request.Content = new StringContent(json, Encoding.UTF8, "application/json");
                        return request;
                    },
                    Name,
                    cancellationToken);

                if (response == null || responseJson == null)
                {
                    return LlmResponse.Error("Claude: No response received");
                }

                if (!response.IsSuccessStatusCode)
                {
                    var errorDetail = ExtractErrorFromResponseBody(responseJson) ?? responseJson;
                    var errorMsg = $"Claude API Error ({response.StatusCode}): {errorDetail}";
                    SendMessage("error", errorMsg);
                    return LlmResponse.Error(errorMsg, ClassifyResponse(response, responseJson));
                }

                return ParseResponse(responseJson, MessageCallback);
            }
            catch (Exception ex) when (!IsCallerCancellation(ex, cancellationToken))
            {
                var errorMsg = $"Error calling Claude API: {ex.Message}";
                SendMessage("error", errorMsg);
                return LlmResponse.Error(errorMsg, ClassifyException(ex));
            }
        }

        protected override bool IsConfigured() => !string.IsNullOrWhiteSpace(_apiKey) && !string.IsNullOrWhiteSpace(_model);

        private static object BuildRequestPayload(IEnumerable<Message> messages, IEnumerable<Tool> tools, string systemPrompt, string model)
        {
            var claudeMessages = messages.Select(m =>
            {
                object content = m.Content ?? "";

                // If content is a list of ContentBlocks, convert to Claude format
                if (m.Content is IEnumerable<ContentBlock> blocks)
                {
                    var contentList = new List<Dictionary<string, object?>>();
                    foreach (var b in blocks)
                    {
                        var dict = new Dictionary<string, object?> { { "type", b.Type } };

                        if (b.Type == "text")
                        {
                            dict["text"] = b.Text;
                        }
                        else if (b.Type == "tool_use")
                        {
                            dict["id"] = b.Id;
                            dict["name"] = b.Name;
                            dict["input"] = b.Input;
                        }

                        contentList.Add(dict);
                    }
                    content = contentList;
                }

                return new { role = m.Role, content };
            }).ToList();

            return new
            {
                model,
                max_tokens = 8192,  // Claude max output tokens
                system = systemPrompt,
                messages = claudeMessages,
                tools = tools.Select(t => new { name = t.Name, description = t.Description, input_schema = t.InputSchema }).ToList()
            };
        }

        private static LlmResponse ParseResponse(string responseJson, Action<string, string>? messageCallback = null)
        {
            try
            {
                var result = JsonSerializer.Deserialize<JsonElement>(responseJson);

                // Check for API errors
                if (result.TryGetProperty("error", out var error))
                {
                    var errorType = error.TryGetProperty("type", out var type) ? type.GetString() : "unknown";
                    var errorMessage = error.TryGetProperty("message", out var msg) ? msg.GetString() : "Unknown error";
                    var errorMsg = $"Claude API returned error: {errorType} - {errorMessage}";
                    messageCallback?.Invoke("error", errorMsg);
                    return LlmResponse.Error(errorMsg, ClassifyErrorType(errorType, errorMessage));
                }

                var llmResponse = new LlmResponse
                {
                    StopReason = result.GetProperty("stop_reason").GetString(),
                    Content = []
                };

                foreach (var block in result.GetProperty("content").EnumerateArray())
                {
                    var blockType = block.GetProperty("type").GetString();
                    if (blockType == "text")
                    {
                        llmResponse.Content.Add(new ContentBlock { Type = "text", Text = block.GetProperty("text").GetString() });
                    }
                    else if (blockType == "tool_use")
                    {
                        // TASK-1098 (FIELD-1093, from DraCode): not when the reply was cut off, as the streaming parse
                        // (TASK-716). The docs: such a reply "contains an incomplete tool use block" — its input usually
                        // still parses as a valid partial object, so only the stop reason tells — and is retried with a higher
                        // max_tokens; kept, a caller continuing after Truncated sends a tool_use with no tool_result.
                        if (IsCutOff(llmResponse.StopReason)) continue;
                        // Deserialize the whole input object so nested objects/arrays are preserved
                        // as structured JsonElement values instead of being flattened to raw JSON
                        // strings via per-property ToString() (CR-L011).
                        var inputDict = JsonSerializer.Deserialize<Dictionary<string, object>>(
                            block.GetProperty("input").GetRawText()) ?? new Dictionary<string, object>();
                        llmResponse.Content.Add(new ContentBlock
                        {
                            Type = "tool_use",
                            Id = block.GetProperty("id").GetString(),
                            Name = block.GetProperty("name").GetString(),
                            Input = inputDict
                        });
                    }
                }

                EnsureCutOffContent(llmResponse.StopReason, llmResponse.Content);

                // Extract token usage (Claude: input_tokens, output_tokens)
                if (result.TryGetProperty("usage", out var usage))
                {
                    llmResponse.Usage = new TokenUsage
                    {
                        PromptTokens = usage.TryGetProperty("input_tokens", out var it) ? it.GetInt32() : 0,
                        CompletionTokens = usage.TryGetProperty("output_tokens", out var ot) ? ot.GetInt32() : 0,
                        Model = result.TryGetProperty("model", out var mdl) ? mdl.GetString() : null
                    };
                }

                return llmResponse;
            }
            catch (Exception ex)
            {
                var errorMsg = $"Error parsing Claude response: {ex.Message}";
                messageCallback?.Invoke("error", errorMsg);
                return LlmResponse.Error(errorMsg, new LlmFailure(LlmFailureKind.InvalidResponse));
            }
        }

        // TASK-531: an error object in the body is classified by its documented type. TASK-1105 (the user's decision): an
        // invalid_request_error whose message is "prompt is too long" is the context window, which Anthropic says only in
        // the text, and a request_too_large (413, the request's size) is too.
        private static LlmFailure ClassifyErrorType(string? errorType, string? errorMessage = null) => new(errorType switch
        {
            "rate_limit_error" => LlmFailureKind.RateLimited,
            "overloaded_error" or "api_error" => LlmFailureKind.ServerError,
            "timeout_error" => LlmFailureKind.Timeout,
            "request_too_large" => LlmFailureKind.ContextWindowExceeded,
            "invalid_request_error" when IsContextWindowMessage(errorMessage) => LlmFailureKind.ContextWindowExceeded,
            "invalid_request_error" => LlmFailureKind.BadRequest,
            "authentication_error" => LlmFailureKind.Unauthorized,
            "billing_error" => LlmFailureKind.Billing,
            "permission_error" => LlmFailureKind.Forbidden,
            "not_found_error" => LlmFailureKind.NotFound,
            _ => LlmFailureKind.Unknown,
        });

        protected override async Task<LlmStreamingResponse> SendMessageStreamingCoreAsync(List<Message> messages, List<Tool> tools, string systemPrompt, CancellationToken cancellationToken)
        {
            if (!IsConfigured())
            {
                return new LlmStreamingResponse
                {
                    GetStreamAsync = () => Task.FromException<IAsyncEnumerable<string>>(
                        new InvalidOperationException("Claude provider is not configured")),
                    Error = "Not configured"
                };
            }

            try
            {
                var payload = new
                {
                    model = _model,
                    max_tokens = 8192,
                    system = systemPrompt,
                    messages = BuildClaudeMessages(messages),
                    tools = tools.Select(t => new { name = t.Name, description = t.Description, input_schema = t.InputSchema }).ToList(),
                    stream = true
                };
                var json = JsonSerializer.Serialize(payload);

                var (response, failure) = await ConnectStreamingAsync(
                    _httpClient,
                    () =>
                    {
                        var request = new HttpRequestMessage(HttpMethod.Post, _baseUrl);
                        request.Content = new StringContent(json, Encoding.UTF8, "application/json");
                        return request;
                    },
                    Name,
                    cancellationToken);

                if (response == null)
                {
                    return StreamingFailure("Failed to connect to Claude API after retries", failure ?? LlmFailure.Unknown);
                }

                // Create response object that will be populated during streaming
                var streamingResponse = new LlmStreamingResponse
                {
                    IsComplete = false,
                    GetStreamAsync = null! // Will be set below
                };
                streamingResponse.Resource = response;

                streamingResponse.GetStreamAsync = async () =>
                {
                    var stream = await response.Content.ReadAsStreamAsync();
                    return ParseClaudeStreamChunksWithToolCapture(ParseSseStream(stream, cancellationToken), streamingResponse, cancellationToken);
                };

                return streamingResponse;
            }
            catch (Exception ex) when (!IsCallerCancellation(ex, cancellationToken))
            {
                SendMessage("error", $"Error calling Claude streaming API: {ex.Message}");
                return StreamingFailure(ex.Message, ClassifyException(ex));
            }
        }

        private static List<object> BuildClaudeMessages(IEnumerable<Message> messages)
        {
            var result = new List<object>();
            foreach (var m in messages)
            {
                object content = m.Content ?? "";

                if (m.Content is IEnumerable<ContentBlock> blocks)
                {
                    var contentList = new List<Dictionary<string, object?>>();
                    foreach (var b in blocks)
                    {
                        var dict = new Dictionary<string, object?> { { "type", b.Type } };

                        if (b.Type == "text")
                        {
                            dict["text"] = b.Text;
                        }
                        else if (b.Type == "tool_use")
                        {
                            dict["id"] = b.Id;
                            dict["name"] = b.Name;
                            dict["input"] = b.Input;
                        }

                        contentList.Add(dict);
                    }
                    content = contentList;
                }

                result.Add(new { role = m.Role, content });
            }
            return result;
        }

        private static async IAsyncEnumerable<string> ParseClaudeStreamChunks(IAsyncEnumerable<string> sseChunks)
        {
            await foreach (var chunk in sseChunks)
            {
                if (string.IsNullOrWhiteSpace(chunk))
                    continue;

                JsonElement json;
                try
                {
                    json = JsonSerializer.Deserialize<JsonElement>(chunk);
                }
                catch
                {
                    continue;
                }

                var eventType = json.TryGetProperty("type", out var type) ? type.GetString() : null;

                if (eventType == "content_block_delta")
                {
                    if (json.TryGetProperty("delta", out var delta) &&
                        delta.TryGetProperty("type", out var deltaType) &&
                        deltaType.GetString() == "text_delta" &&
                        delta.TryGetProperty("text", out var text))
                    {
                        var textValue = text.GetString();
                        if (!string.IsNullOrEmpty(textValue))
                        {
                            yield return textValue;
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Parses Claude streaming chunks and captures tool calls for the FinalResponse.
        /// Yields text chunks for real-time display while accumulating the full response.
        /// </summary>
        private static async IAsyncEnumerable<string> ParseClaudeStreamChunksWithToolCapture(
            IAsyncEnumerable<string> sseChunks,
            LlmStreamingResponse streamingResponse,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var contentBlocks = new List<ContentBlock>();
            var currentToolUseBlock = (ContentBlock?)null;
            var toolInputBuilder = new StringBuilder();
            var textBuilder = new StringBuilder();
            string? stopReason = null;
            TokenUsage? tokenUsage = null;
            (string? Type, string? Message)? streamError = null;

            await foreach (var chunk in sseChunks.WithCancellation(cancellationToken))
            {
                if (streamError != null)
                    break;

                if (string.IsNullOrWhiteSpace(chunk))
                    continue;

                JsonElement json;
                try
                {
                    json = JsonSerializer.Deserialize<JsonElement>(chunk);
                }
                catch
                {
                    continue;
                }

                var eventType = json.TryGetProperty("type", out var type) ? type.GetString() : null;

                switch (eventType)
                {
                    case "message_start":
                        // Initial message event contains input token count
                        if (json.TryGetProperty("message", out var msgStart) &&
                            msgStart.TryGetProperty("usage", out var startUsage))
                        {
                            tokenUsage = new TokenUsage
                            {
                                PromptTokens = startUsage.TryGetProperty("input_tokens", out var it) ? it.GetInt32() : 0
                            };
                        }
                        break;

                    case "content_block_start":
                        // New content block starting
                        if (json.TryGetProperty("content_block", out var contentBlock))
                        {
                            var blockType = contentBlock.TryGetProperty("type", out var bt) ? bt.GetString() : null;

                            if (blockType == "tool_use")
                            {
                                // Starting a tool_use block
                                currentToolUseBlock = new ContentBlock
                                {
                                    Type = "tool_use",
                                    Id = contentBlock.TryGetProperty("id", out var id) ? id.GetString() : null,
                                    Name = contentBlock.TryGetProperty("name", out var name) ? name.GetString() : null,
                                    Input = new Dictionary<string, object>()
                                };
                                toolInputBuilder.Clear();
                            }
                            else if (blockType == "text")
                            {
                                // Text block - will be filled by deltas
                            }
                        }
                        break;

                    case "content_block_delta":
                        if (json.TryGetProperty("delta", out var delta))
                        {
                            var deltaType = delta.TryGetProperty("type", out var dt) ? dt.GetString() : null;

                            if (deltaType == "text_delta" && delta.TryGetProperty("text", out var text))
                            {
                                var textValue = text.GetString();
                                if (!string.IsNullOrEmpty(textValue))
                                {
                                    textBuilder.Append(textValue);
                                    yield return textValue;
                                }
                            }
                            else if (deltaType == "input_json_delta" && delta.TryGetProperty("partial_json", out var partialJson))
                            {
                                // Accumulate tool input JSON
                                var jsonChunk = partialJson.GetString();
                                if (!string.IsNullOrEmpty(jsonChunk))
                                {
                                    toolInputBuilder.Append(jsonChunk);
                                }
                            }
                        }
                        break;

                    case "content_block_stop":
                        // Content block finished
                        if (currentToolUseBlock != null)
                        {
                            // Parse accumulated tool input
                            var inputJson = toolInputBuilder.ToString();
                            if (!string.IsNullOrEmpty(inputJson))
                            {
                                try
                                {
                                    // Preserve nested structure by deserializing the whole object
                                    // rather than per-property ToString() (CR-L011).
                                    currentToolUseBlock.Input = JsonSerializer.Deserialize<Dictionary<string, object>>(inputJson)
                                        ?? new Dictionary<string, object>();
                                }
                                catch
                                {
                                    // If parsing fails, store raw JSON
                                    currentToolUseBlock.Input = new Dictionary<string, object> { ["_raw"] = inputJson };
                                }
                            }
                            contentBlocks.Add(currentToolUseBlock);
                            currentToolUseBlock = null;
                            toolInputBuilder.Clear();
                        }
                        break;

                    case "message_delta":
                        // Message-level delta, contains stop_reason and output token usage
                        if (json.TryGetProperty("delta", out var msgDelta) &&
                            msgDelta.TryGetProperty("stop_reason", out var sr))
                        {
                            stopReason = sr.GetString();
                        }
                        if (json.TryGetProperty("usage", out var deltaUsage))
                        {
                            var outputTokens = deltaUsage.TryGetProperty("output_tokens", out var ot) ? ot.GetInt32() : 0;
                            if (tokenUsage != null)
                                tokenUsage.CompletionTokens = outputTokens;
                            else
                                tokenUsage = new TokenUsage { CompletionTokens = outputTokens };
                        }
                        break;

                    case "message_stop":
                        // Message complete
                        break;

                    case "error":
                        // TASK-716: an error event mid-stream (overloaded, for one) ends the message; it was ignored and
                        // the cut-off turn reported as end_turn (measured).
                        var error = json.TryGetProperty("error", out var errorElement) && errorElement.ValueKind == JsonValueKind.Object
                            ? errorElement
                            : default;
                        streamError = (
                            error.ValueKind == JsonValueKind.Object && error.TryGetProperty("type", out var et) ? et.GetString() : null,
                            error.ValueKind == JsonValueKind.Object && error.TryGetProperty("message", out var em) ? em.GetString() : null);
                        break;
                }
            }

            // Build final response with all content
            var finalContent = new List<ContentBlock>();

            // Add accumulated text as a content block
            var accumulatedText = textBuilder.ToString();
            if (!string.IsNullOrEmpty(accumulatedText))
            {
                finalContent.Add(new ContentBlock { Type = "text", Text = accumulatedText });
            }

            // Add any tool_use blocks. TASK-716: not when the reply was cut off — the last call's input is truncated, and it
            // was kept (measured), as the OpenAI-style stream parser already refuses (SH-M161).
            if (!IsCutOff(stopReason))
                finalContent.AddRange(contentBlocks);
            EnsureCutOffContent(stopReason, finalContent);

            if (streamError is { } failed)
            {
                var errorMsg = $"Claude API returned error: {failed.Type ?? "unknown"} - {failed.Message ?? "Unknown error"}";
                streamingResponse.FinalResponse = LlmResponse.Error(errorMsg, ClassifyErrorType(failed.Type, failed.Message));
                streamingResponse.FinalResponse.Content = finalContent;
                streamingResponse.FinalResponse.Usage = tokenUsage;
                streamingResponse.Error = errorMsg;
                streamingResponse.StopReason = "error";
                streamingResponse.AccumulatedText = accumulatedText;
                streamingResponse.Usage = tokenUsage;
                streamingResponse.IsComplete = true;
                yield break;
            }

            // Populate the streaming response with final data
            streamingResponse.FinalResponse = new LlmResponse
            {
                StopReason = stopReason ?? "end_turn",
                Content = finalContent,
                Usage = tokenUsage
            };
            streamingResponse.StopReason = stopReason ?? "end_turn";
            streamingResponse.AccumulatedText = accumulatedText;
            streamingResponse.Usage = tokenUsage;
            streamingResponse.IsComplete = true;
        }

        /// <summary>
        /// TASK-1098: the stop reasons that cut a reply off mid-output — the token limit, and the context window (which the
        /// Messages API docs say to treat as truncated; returned on Claude 4.5 and later). A tool call in such a reply may be
        /// incomplete, its input still parseable, so neither parse returns it.
        /// </summary>
        internal static bool IsCutOff(string? stopReason) => stopReason is "max_tokens" or "model_context_window_exceeded";

        /// <summary>
        /// TASK-1098's merge gate: a cut-off reply that held only the dropped tool call (or only blank text beside it) would
        /// leave an assistant turn the API refuses when the conversation continues — no content, or an empty text block. Blank
        /// text is dropped, and a reply left with nothing gets a short note, as the Messages API docs' own truncation example
        /// appends one.
        /// </summary>
        private static void EnsureCutOffContent(string? stopReason, List<ContentBlock> content)
        {
            if (!IsCutOff(stopReason)) return;
            content.RemoveAll(b => b.Type == "text" && string.IsNullOrWhiteSpace(b.Text));
            if (content.Count == 0)
                content.Add(new ContentBlock { Type = "text", Text = "[Output cut off before the tool call was complete.]" });
        }
    }
}
