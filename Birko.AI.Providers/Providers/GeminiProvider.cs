using Birko.AI.Models;
using Birko.AI.Tools;
using System.Text;
using System.Text.Json;

namespace Birko.AI.Providers
{
    public class GeminiProvider : LlmProviderBase
    {
        private readonly HttpClient _httpClient;
        private readonly string _apiKey;
        private readonly string _model;
        private readonly string? _baseUrl;

        public override string Name => "Gemini";

        protected override string? RequestModel => _model;

        public GeminiProvider(string apiKey, string model = "gemini-2.0-flash-exp", string baseUrl = "https://generativelanguage.googleapis.com/v1beta/models/", HttpMessageHandler? handler = null)
        {
            _apiKey = apiKey;
            _model = model;
            // handler is a test seam (inject a fake HttpMessageHandler); production callers omit it.
            _httpClient = new HttpClient(handler ?? new HttpClientHandler());
            _baseUrl = baseUrl;
        }

        protected override async Task<LlmResponse> SendMessageCoreAsync(List<Message> messages, List<Tool> tools, string systemPrompt, CancellationToken cancellationToken)
        {
            if (!IsConfigured()) return NotConfigured();

            try
            {
                var payload = BuildRequestPayload(messages, tools, systemPrompt);
                var json = JsonSerializer.Serialize(payload);
                var url = $"{_baseUrl}{_model}:generateContent?key={_apiKey}";

                // Use retry logic for transient failures
                var (response, responseJson) = await SendWithRetryAsync(
                    _httpClient,
                    () =>
                    {
                        var request = new HttpRequestMessage(HttpMethod.Post, url);
                        request.Content = new StringContent(json, Encoding.UTF8, "application/json");
                        return request;
                    },
                    Name,
                    cancellationToken);

                if (response == null || responseJson == null)
                {
                    return LlmResponse.Error("Gemini: No response received");
                }

                if (!response.IsSuccessStatusCode)
                {
                    var errorDetail = ExtractErrorFromResponseBody(responseJson) ?? responseJson;
                    var errorMsg = $"Gemini API Error ({response.StatusCode}): {errorDetail}";
                    SendMessage("error", errorMsg);
                    return LlmResponse.Error(errorMsg, ClassifyResponse(response, responseJson));
                }

                return ParseResponse(responseJson, MessageCallback);
            }
            catch (Exception ex) when (!IsCallerCancellation(ex, cancellationToken))
            {
                var errorMsg = $"Error calling Gemini API: {ex.Message}";
                SendMessage("error", errorMsg);
                return LlmResponse.Error(errorMsg, ClassifyException(ex));
            }
        }

        protected override bool IsConfigured() => !string.IsNullOrWhiteSpace(_apiKey) && !string.IsNullOrWhiteSpace(_model);

        // Gemini's functionCall carries no id, so the parser invents one (a GUID) for the agent's tool_use
        // block, and the agent's tool_result carries only that id. Gemini's functionResponse must name the
        // FUNCTION it answers, so the id is resolved back to the name from the assistant turn that made the
        // call (TASK-554 — it used to send the GUID as the name).
        private static Dictionary<string, string> FunctionNamesById(IEnumerable<Message> messages)
        {
            var names = new Dictionary<string, string>();
            foreach (var message in messages)
            {
                if (message.Role != "assistant")
                    continue;
                if (message.Content is IEnumerable<ContentBlock> blocks)
                {
                    foreach (var b in blocks)
                        if (b.Type == "tool_use" && b.Id != null && b.Name != null)
                            names[b.Id] = b.Name;
                }
                else if (message.Content is JsonElement { ValueKind: JsonValueKind.Array } array)
                {
                    foreach (var e in array.EnumerateArray())
                        if (e.ValueKind == JsonValueKind.Object
                            && e.TryGetProperty("type", out var t) && t.GetString() == "tool_use"
                            && e.TryGetProperty("id", out var id) && id.GetString() is { } idText
                            && e.TryGetProperty("name", out var n) && n.GetString() is { } name)
                            names[idText] = name;
                }
            }
            return names;
        }

        private static object FunctionResponse(Dictionary<string, string> functionNames, string? toolUseId, string? result) => new
        {
            functionResponse = new
            {
                // No matching call in the conversation (a trimmed history): the id is all there is.
                name = toolUseId != null && functionNames.TryGetValue(toolUseId, out var name) ? name : toolUseId,
                response = new { result }
            }
        };

        private static object BuildRequestPayload(IEnumerable<Message> messages, IEnumerable<Tool> tools, string systemPrompt)
        {
            // Gemini documents that `contents` roles alternate user / model. Two messages in a row with one
            // role — a hook's AppendUserMessage after a tool-result turn (TASK-546) — become ONE content with
            // both messages' parts in order, in the request only; the agent's conversation is unchanged.
            var turns = new List<(string Role, List<object> Parts)>();
            var functionNames = FunctionNamesById(messages);

            foreach (var message in messages)
            {
                var role = message.Role == "assistant" ? "model" : "user";
                var parts = new List<object>();

                // Handle different content types
                if (message.Content is string textContent)
                {
                    parts.Add(new { text = textContent });
                }
                else if (message.Content is IEnumerable<ContentBlock> blocks)
                {
                    // Handle ContentBlock objects from assistant or parsed responses
                    foreach (var block in blocks)
                    {
                        if (block.Type == "text" && !string.IsNullOrEmpty(block.Text))
                        {
                            parts.Add(new { text = block.Text });
                        }
                        else if (block.Type == "tool_use" && block.Name != null)
                        {
                            // Gemini represents tool calls as functionCall parts
                            parts.Add(new
                            {
                                functionCall = new
                                {
                                    name = block.Name,
                                    args = block.Input ?? new Dictionary<string, object>()
                                }
                            });
                        }
                    }
                }
                else if (message.Content is List<object> contentList)
                {
                    // Tool results from agent
                    foreach (var item in contentList)
                    {
                        if (item is JsonElement jsonElement)
                        {
                            if (jsonElement.TryGetProperty("type", out var typeEl) && typeEl.GetString() == "tool_result")
                            {
                                var toolUseId = jsonElement.GetProperty("tool_use_id").GetString();
                                var resultContent = jsonElement.GetProperty("content").GetString();
                                parts.Add(FunctionResponse(functionNames, toolUseId, resultContent));
                            }
                        }
                        else
                        {
                            // Check if it's an anonymous object with type property
                            var itemType = item.GetType();
                            var typeProp = itemType.GetProperty("type");

                            if (typeProp != null)
                            {
                                var typeValue = typeProp.GetValue(item)?.ToString();
                                if (typeValue == "tool_result")
                                {
                                    var toolUseIdProp = itemType.GetProperty("tool_use_id");
                                    var contentProp = itemType.GetProperty("content");

                                    if (toolUseIdProp != null && contentProp != null)
                                    {
                                        var toolUseId = toolUseIdProp.GetValue(item)?.ToString();
                                        var resultContent = contentProp.GetValue(item)?.ToString();
                                        parts.Add(FunctionResponse(functionNames, toolUseId, resultContent));
                                    }
                                }
                            }
                            else
                            {
                                // Fallback: convert to string
                                parts.Add(new { text = item?.ToString() ?? string.Empty });
                            }
                        }
                    }
                }
                else if (message.Content != null)
                {
                    // Fallback for unknown types
                    parts.Add(new { text = message.Content.ToString() ?? string.Empty });
                }

                if (parts.Count == 0)
                    continue;
                if (turns.Count > 0 && turns[^1].Role == role)
                    turns[^1].Parts.AddRange(parts);
                else
                    turns.Add((role, parts));
            }

            var contents = turns.Select(t => (object)new { role = t.Role, parts = t.Parts.ToArray() }).ToList();

            var payload = new
            {
                contents = contents.ToArray(),
                systemInstruction = new { parts = new[] { new { text = systemPrompt } } },
                generationConfig = new
                {
                    maxOutputTokens = 8192  // Gemini 2.0 max output tokens
                }
            };

            // Only add tools if there are any
            if (tools.Any())
            {
                return new
                {
                    contents = payload.contents,
                    systemInstruction = payload.systemInstruction,
                    generationConfig = payload.generationConfig,
                    tools = new[]
                    {
                        new
                        {
                            functionDeclarations = tools.Select(t => new
                            {
                                name = t.Name,
                                description = t.Description,
                                parameters = t.InputSchema
                            }).ToArray()
                        }
                    }
                };
            }

            return payload;
        }

        private static LlmResponse ParseResponse(string responseJson, Action<string, string>? messageCallback = null)
        {
            try
            {
                var result = JsonSerializer.Deserialize<JsonElement>(responseJson);
                var llmResponse = new LlmResponse { Content = [] };

                // Check for API errors
                if (result.TryGetProperty("error", out var error))
                {
                    var errorMessage = error.TryGetProperty("message", out var msg) ? msg.GetString() : "Unknown error";
                    var errorMsg = $"Gemini API returned error: {errorMessage}";
                    messageCallback?.Invoke("error", errorMsg);
                    return LlmResponse.Error(errorMsg);
                }

                if (result.TryGetProperty("candidates", out var candidates) && candidates.GetArrayLength() > 0)
                {
                    var candidate = candidates[0];

                    // Check finish reason
                    if (candidate.TryGetProperty("finishReason", out var finishReason))
                    {
                        var reason = finishReason.GetString();
                        if (reason == "SAFETY" || reason == "RECITATION")
                        {
                            var errorMsg = $"Gemini blocked response: {reason}";
                            messageCallback?.Invoke("error", errorMsg);
                            return LlmResponse.Error(errorMsg);
                        }
                    }

                    if (candidate.TryGetProperty("content", out var content) &&
                        content.TryGetProperty("parts", out var parts))
                    {
                        foreach (var part in parts.EnumerateArray())
                        {
                            if (part.TryGetProperty("text", out var textElement))
                            {
                                // TASK-716: a text part after a function call no longer turns the turn back into end_turn
                                // (the call was dropped, measured); any function call makes it a tool turn.
                                if (llmResponse.StopReason != "tool_use")
                                    llmResponse.StopReason = "end_turn";
                                llmResponse.Content.Add(new ContentBlock { Type = "text", Text = textElement.GetString() });
                            }
                            else if (part.TryGetProperty("functionCall", out var functionCall))
                            {
                                llmResponse.StopReason = "tool_use";
                                var args = new Dictionary<string, object>();
                                if (functionCall.TryGetProperty("args", out var argsElement))
                                {
                                    // Preserve nested structure instead of per-property ToString() (CR-L011).
                                    args = JsonSerializer.Deserialize<Dictionary<string, object>>(argsElement.GetRawText())
                                        ?? new Dictionary<string, object>();
                                }
                                llmResponse.Content.Add(new ContentBlock
                                {
                                    Type = "tool_use",
                                    Id = Guid.NewGuid().ToString(),
                                    Name = functionCall.GetProperty("name").GetString(),
                                    Input = args
                                });
                            }
                        }
                    }
                }

                // If no stop reason was set, default to end_turn
                if (string.IsNullOrEmpty(llmResponse.StopReason))
                {
                    llmResponse.StopReason = "end_turn";
                }

                // Extract token usage (Gemini: usageMetadata)
                if (result.TryGetProperty("usageMetadata", out var usageMeta))
                {
                    llmResponse.Usage = new TokenUsage
                    {
                        PromptTokens = usageMeta.TryGetProperty("promptTokenCount", out var ptc) ? ptc.GetInt32() : 0,
                        CompletionTokens = usageMeta.TryGetProperty("candidatesTokenCount", out var ctc) ? ctc.GetInt32() : 0,
                        Model = result.TryGetProperty("modelVersion", out var mdl) ? mdl.GetString() : null
                    };
                }

                return llmResponse;
            }
            catch (Exception ex)
            {
                var errorMsg = $"Error parsing Gemini response: {ex.Message}";
                messageCallback?.Invoke("error", errorMsg);
                return LlmResponse.Error(errorMsg, new LlmFailure(LlmFailureKind.InvalidResponse));
            }
        }

        protected override async Task<LlmStreamingResponse> SendMessageStreamingCoreAsync(List<Message> messages, List<Tool> tools, string systemPrompt, CancellationToken cancellationToken)
        {
            if (!IsConfigured())
            {
                return new LlmStreamingResponse
                {
                    GetStreamAsync = () => Task.FromException<IAsyncEnumerable<string>>(
                        new InvalidOperationException("Gemini provider is not configured")),
                    Error = "Not configured"
                };
            }

            try
            {
                var payload = BuildRequestPayload(messages, tools, systemPrompt);
                var json = JsonSerializer.Serialize(payload);
                var url = $"{_baseUrl}{_model}:streamGenerateContent?alt=sse&key={_apiKey}";

                var (response, failure) = await ConnectStreamingAsync(
                    _httpClient,
                    () =>
                    {
                        var request = new HttpRequestMessage(HttpMethod.Post, url);
                        request.Content = new StringContent(json, Encoding.UTF8, "application/json");
                        return request;
                    },
                    Name,
                    cancellationToken);

                if (response == null)
                {
                    return StreamingFailure("Failed to connect to Gemini API after retries", failure ?? LlmFailure.Unknown);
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
                    return ParseGeminiStreamChunksWithToolCapture(ParseSseStream(stream, cancellationToken), streamingResponse, cancellationToken);
                };

                return streamingResponse;
            }
            catch (Exception ex) when (!IsCallerCancellation(ex, cancellationToken))
            {
                SendMessage("error", $"Error calling Gemini streaming API: {ex.Message}");
                return StreamingFailure(ex.Message, ClassifyException(ex));
            }
        }

        private static async IAsyncEnumerable<string> ParseGeminiStreamChunks(IAsyncEnumerable<string> sseChunks)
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

                if (!json.TryGetProperty("candidates", out var candidates) || candidates.GetArrayLength() == 0)
                    continue;

                var candidate = candidates[0];
                if (!candidate.TryGetProperty("content", out var content))
                    continue;

                if (!content.TryGetProperty("parts", out var parts))
                    continue;

                foreach (var part in parts.EnumerateArray())
                {
                    if (part.TryGetProperty("text", out var text))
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
        /// Parses Gemini streaming chunks with tool call capture.
        /// Yields text chunks for real-time display while accumulating tool calls.
        /// </summary>
        private static async IAsyncEnumerable<string> ParseGeminiStreamChunksWithToolCapture(
            IAsyncEnumerable<string> sseChunks,
            LlmStreamingResponse streamingResponse,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var textBuilder = new System.Text.StringBuilder();
            var toolCalls = new List<ContentBlock>();
            string? finishReason = null;
            TokenUsage? tokenUsage = null;

            await foreach (var chunk in sseChunks.WithCancellation(cancellationToken))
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

                // Capture usage metadata from any chunk (Gemini includes it in the final chunk)
                if (json.TryGetProperty("usageMetadata", out var usageMeta))
                {
                    tokenUsage = new TokenUsage
                    {
                        PromptTokens = usageMeta.TryGetProperty("promptTokenCount", out var ptc) ? ptc.GetInt32() : 0,
                        CompletionTokens = usageMeta.TryGetProperty("candidatesTokenCount", out var ctc) ? ctc.GetInt32() : 0
                    };
                }

                if (!json.TryGetProperty("candidates", out var candidates) || candidates.GetArrayLength() == 0)
                    continue;

                var candidate = candidates[0];

                // Capture finish reason
                if (candidate.TryGetProperty("finishReason", out var fr))
                {
                    finishReason = fr.GetString();
                }

                if (!candidate.TryGetProperty("content", out var content))
                    continue;

                if (!content.TryGetProperty("parts", out var parts))
                    continue;

                foreach (var part in parts.EnumerateArray())
                {
                    if (part.TryGetProperty("text", out var text))
                    {
                        var textValue = text.GetString();
                        if (!string.IsNullOrEmpty(textValue))
                        {
                            textBuilder.Append(textValue);
                            yield return textValue;
                        }
                    }
                    else if (part.TryGetProperty("functionCall", out var functionCall))
                    {
                        // Capture tool call
                        // TASK-716: the whole object, as the sync parser reads it (CR-L011); a nested argument used to
                        // arrive as its JSON text.
                        var args = new Dictionary<string, object>();
                        if (functionCall.TryGetProperty("args", out var argsElement) && argsElement.ValueKind == JsonValueKind.Object)
                        {
                            args = JsonSerializer.Deserialize<Dictionary<string, object>>(argsElement.GetRawText())
                                ?? new Dictionary<string, object>();
                        }

                        toolCalls.Add(new ContentBlock
                        {
                            Type = "tool_use",
                            Id = Guid.NewGuid().ToString(),
                            Name = functionCall.TryGetProperty("name", out var name) ? name.GetString() : null,
                            Input = args
                        });
                    }
                }
            }

            // Build final response
            var finalContent = new List<ContentBlock>();

            // Add accumulated text
            var accumulatedText = textBuilder.ToString();
            if (!string.IsNullOrEmpty(accumulatedText))
            {
                finalContent.Add(new ContentBlock { Type = "text", Text = accumulatedText });
            }

            // Add tool calls
            finalContent.AddRange(toolCalls);

            // Determine stop reason
            string stopReason;
            if (toolCalls.Count > 0)
            {
                stopReason = "tool_use";
            }
            else if (finishReason == "SAFETY" || finishReason == "RECITATION")
            {
                stopReason = "error";
            }
            else
            {
                stopReason = "end_turn";
            }

            // Populate streaming response. TASK-716: a blocked stream says why, as the sync path does; it ended in an
            // error with no message, which the agent reported as "Unknown LLM error" (measured).
            if (stopReason == "error")
            {
                var errorMsg = $"Gemini blocked response: {finishReason}";
                streamingResponse.FinalResponse = LlmResponse.Error(errorMsg);
                streamingResponse.FinalResponse.Content = finalContent;
                streamingResponse.FinalResponse.Usage = tokenUsage;
                streamingResponse.Error = errorMsg;
            }
            else
            {
                streamingResponse.FinalResponse = new LlmResponse
                {
                    StopReason = stopReason,
                    Content = finalContent,
                    Usage = tokenUsage
                };
            }
            streamingResponse.StopReason = stopReason;
            streamingResponse.AccumulatedText = accumulatedText;
            streamingResponse.Usage = tokenUsage;
            streamingResponse.IsComplete = true;
        }
    }
}
