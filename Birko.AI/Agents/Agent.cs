using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using Birko.AI.Models;
using Birko.AI.Providers;
using Birko.AI.Tools;

namespace Birko.AI.Agents
{
    public abstract class Agent
    {
        private readonly ILlmProvider _llmProvider;
        private readonly AgentOptions _options;
        private List<Tool> _tools;
        private Action<string, string>? _messageCallback;
        private ICommandSandbox? _commandSandbox;

        protected Agent(ILlmProvider llmProvider, AgentOptions? options = null, Action<string, string>? messageCallback = null)
        {
            _llmProvider = llmProvider ?? throw new ArgumentNullException(nameof(llmProvider));
            _options = options ?? new AgentOptions();
            _tools = CreateTools();
            _messageCallback = messageCallback;

            // SH-M155: a provider may be shared by several agents; one constructed without a callback must not wipe the
            // sink another configured. With a callback the provider's messages go to it (a provider has one callback).
            if (messageCallback != null)
                _llmProvider.MessageCallback = messageCallback;

            foreach (var tool in _tools)
            {
                tool.MessageCallback = messageCallback;
                tool.Options = _options;
            }
        }

        /// <summary>
        /// Prepares every command this agent's <see cref="RunCommandTool"/> runs (TASK-1076, for DraCode's TASK-245): a clean
        /// environment, a wrapper such as <see cref="BubblewrapSandbox"/>. May be set at any time; it reaches every
        /// <see cref="RunCommandTool"/> the agent has, including one added later with <see cref="AddTool"/> (TASK-1124) and
        /// after <see cref="RebuildTools"/>. Null leaves each tool with its own <see cref="RunCommandTool.Sandbox"/>, which
        /// this never replaces (TASK-1125). On the agent rather than <see cref="AgentOptions"/>, which lives in the
        /// zero-dependency Birko.AI.Contracts.
        /// </summary>
        public ICommandSandbox? CommandSandbox
        {
            get => _commandSandbox;
            set
            {
                _commandSandbox = value;
                ApplyCommandSandbox();
            }
        }

        private void ApplyCommandSandbox()
        {
            foreach (var tool in _tools.OfType<RunCommandTool>())
                tool.AgentSandbox = _commandSandbox;
        }

        public void SetMessageCallback(Action<string, string>? callback)
        {
            _messageCallback = callback;
            _llmProvider.MessageCallback = callback;

            foreach (var tool in _tools)
            {
                tool.MessageCallback = callback;
                tool.Options = _options;
            }
        }

        protected void SendMessage(string type, string content)
        {
            _messageCallback?.Invoke(type, content);
        }

        protected abstract string SystemPrompt { get; }

        protected virtual List<Tool> CreateTools()
        {
            return
            [
                new ListFilesTool(),
                new ReadFileTool(),
                new WriteFileTool(),
                new EditFileTool(),
                new AppendToFileTool(),
                new DeleteFileTool(),
                new MoveFileTool(),
                new SearchCodeTool(),
                new RunCommandTool(),
                new DisplayTextTool(),
                new AskUserTool()
            ];
        }

        /// <summary>
        /// Rebuilds the tools list. Call this from derived class constructors
        /// after setting fields that CreateTools() depends on.
        /// </summary>
        protected void RebuildTools()
        {
            _tools = CreateTools();
            ApplyCommandSandbox();
            foreach (var tool in _tools)
            {
                tool.MessageCallback = _messageCallback;
                tool.Options = _options;
            }
        }

        public ILlmProvider Provider => _llmProvider;
        public IReadOnlyList<Tool> Tools => _tools;

        /// <summary>
        /// The tools offered to the model on the next call (TASK-1100, the user's decision: decided per call, so a prompt
        /// callback set after construction counts). <c>ask_user</c> is offered only when someone can answer it — a prompt
        /// callback on an interactive agent, or <see cref="AgentOptions.DefaultPromptResponse"/> on a non-interactive one —
        /// and <c>display_text</c> only when a person is attached (an interactive agent whose <c>ask_user</c> has a prompt
        /// callback; with no <c>ask_user</c> at all, an interactive agent with a message callback). Elsewhere both only ever
        /// answered errors or showed text to nobody (DraCode TASK-300 removed them by hand). Every other tool is offered.
        /// </summary>
        public IReadOnlyList<Tool> OfferedTools => ToolsForCall(null);

        private List<Tool> ToolsForCall(IReadOnlyList<Message>? conversation)
        {
            {
                var tools = _tools;
                // TASK-1100's merge gate: a tool the conversation already called stays defined for the rest of it — a history
                // holding a tool_use for a tool the request no longer defines (or no tools at all) is refused by the API.
                var used = UsedToolNames(conversation);
                var askUser = tools.OfType<AskUserTool>().FirstOrDefault();
                var personAttached = _options.Interactive
                    && (askUser != null ? askUser.PromptCallback != null : _messageCallback != null);
                if (personAttached && askUser?.PromptCallback != null) return tools;
                return tools.Where(t => used.Contains(t.Name) || t switch
                {
                    AskUserTool ask => _options.Interactive ? ask.PromptCallback != null : !string.IsNullOrEmpty(_options.DefaultPromptResponse),
                    DisplayTextTool => personAttached,
                    _ => true,
                }).ToList();
            }
        }

        private static HashSet<string> UsedToolNames(IReadOnlyList<Message>? conversation)
        {
            var used = new HashSet<string>(StringComparer.Ordinal);
            if (conversation == null) return used;
            foreach (var message in conversation)
            {
                if (message.Role != "assistant") continue;
                if (message.Content is IEnumerable<ContentBlock> blocks)
                {
                    foreach (var block in blocks)
                        if (block.Type == "tool_use" && block.Name != null) used.Add(block.Name);
                }
                // A conversation read back from JSON holds its content raw (TASK-535's checkpoints, MessageText).
                else if (message.Content is JsonElement { ValueKind: JsonValueKind.Array } array)
                {
                    foreach (var element in array.EnumerateArray())
                        if (element.ValueKind == JsonValueKind.Object
                            && TryString(element, "type") == "tool_use" && TryString(element, "name") is { } name)
                            used.Add(name);
                }
            }
            return used;

            static string? TryString(JsonElement element, string property)
            {
                foreach (var p in element.EnumerateObject())
                    if (string.Equals(p.Name, property, StringComparison.OrdinalIgnoreCase) && p.Value.ValueKind == JsonValueKind.String)
                        return p.Value.GetString();
                return null;
            }
        }
        public string ProviderName => _llmProvider.Name;
        public AgentOptions Options => _options;

        // SH-L158: copy-on-write. The tool list is handed to the provider and scanned during a run; mutating it in place
        // changed or broke a call in flight. A change applies from the next model call.
        public void AddTool(Tool tool)
        {
            ArgumentNullException.ThrowIfNull(tool);
            tool.MessageCallback = _messageCallback;
            tool.Options = _options;
            // TASK-1124: a run tool added after CommandSandbox was set ran its commands unconfined.
            if (tool is RunCommandTool run) run.AgentSandbox = _commandSandbox;
            _tools = [.. _tools, tool];
        }

        public bool RemoveTool(string toolName)
        {
            var tool = _tools.FirstOrDefault(t => t.Name == toolName);
            if (tool == null) return false;
            _tools = _tools.Where(t => !ReferenceEquals(t, tool)).ToList();
            return true;
        }

        public string WorkingDirectory => _options.WorkingDirectory;
        public bool Verbose => _options.Verbose;

        protected static string GetFileOperationGuidelines()
        {
            return @"- Always explore the workspace first with list_files before making assumptions
- CRITICAL: Before creating a file with write_file, check if it already exists using list_files or read_file
- If a file exists, use edit_file or append_to_file instead of write_file to preserve existing content
- Read existing files before modifying them with read_file
- Use search_code to find specific content before editing/appending
- Use edit_file for surgical changes to existing files
- Use write_file only for creating NEW files or when you explicitly want to replace entire file content
- Use append_to_file to add content to the end of a file
- When making multiple changes to the same file, use edit_file for each change or read the file first, make all changes, then write once";
        }

        protected static string GetCommonBestPractices()
        {
            return @"- Test your code after making changes
- If something fails, analyze the error and try a different approach
- Be methodical and thorough";
        }

        protected virtual string GetDepthGuidance()
        {
            return Options.ModelDepth switch
            {
                <= 3 => @"
Reasoning approach: Quick and efficient
- Make direct, straightforward decisions
- Prioritize speed over exhaustive analysis
- Use common patterns and best practices",
                >= 7 => @"
Reasoning approach: Deep and thorough
- Think carefully through multiple approaches before acting
- Consider edge cases and potential issues
- Analyze trade-offs and document your reasoning
- Be extra careful with changes that could have side effects",
                _ => @"
Reasoning approach: Balanced
- Think step-by-step about what you need to do
- Consider important edge cases
- Balance thoroughness with efficiency"
            };
        }

        /// <summary>
        /// Observes and steers runs: per-iteration and per-tool-call hooks. Read once at the start of
        /// each run. Like the tools list, it is shared by every run on this instance — an agent is not
        /// safe for concurrent runs.
        /// </summary>
        public IAgentHooks? Hooks { get; set; }

        /// <summary>
        /// The system prompt the next model call will send — <see cref="SystemPrompt"/>, readable from
        /// outside the agent.
        /// </summary>
        public string CurrentSystemPrompt => SystemPrompt;

        /// <summary>Runs <paramref name="task"/> and returns the conversation. To learn how the run ended, use <see cref="RunWithOutcomeAsync"/>.</summary>
        public async Task<List<Message>> RunAsync(string task, int? maxIterations = null, CancellationToken cancellationToken = default)
            => (await RunWithOutcomeAsync(task, maxIterations, cancellationToken)).Conversation;

        /// <summary>
        /// Runs <paramref name="task"/> and returns the conversation with how the run ended (TASK-660): completed, an LLM
        /// failure with its classified cause, not configured, out of iterations, truncated, or stopped otherwise. The
        /// conversation is the one <see cref="RunAsync"/> returns. Cancellation throws, as there.
        /// </summary>
        public async Task<AgentRunResult> RunWithOutcomeAsync(string task, int? maxIterations = null, CancellationToken cancellationToken = default)
        {
            var conversation = new List<Message>
            {
                new() { Role = "user", Content = task }
            };
            return await RunWithHistoryAsync(conversation, maxIterations, cancellationToken);
        }

        /// <summary>Adds a user message and continues the run. To learn how the run ended, use <see cref="ContinueWithOutcomeAsync"/>.</summary>
        public async Task<List<Message>> ContinueAsync(List<Message> conversationHistory, string newUserMessage, int? maxIterations = null, CancellationToken cancellationToken = default)
            => (await ContinueWithOutcomeAsync(conversationHistory, newUserMessage, maxIterations, cancellationToken)).Conversation;

        /// <summary>Like <see cref="ContinueAsync"/>, returning how the run ended as well (TASK-660).</summary>
        public async Task<AgentRunResult> ContinueWithOutcomeAsync(List<Message> conversationHistory, string newUserMessage, int? maxIterations = null, CancellationToken cancellationToken = default)
        {
            var conversation = new List<Message>(conversationHistory);
            conversation.Add(new Message { Role = "user", Content = newUserMessage });
            return await RunWithHistoryAsync(conversation, maxIterations, cancellationToken);
        }

        /// <summary>
        /// Continues a run from a saved conversation exactly as it stands — no user message is added,
        /// so a conversation ending in a tool-result turn goes to the model as the next request. The
        /// caller's sequence is copied, never modified.
        /// </summary>
        /// <exception cref="ArgumentException">The conversation is empty, or ends in an assistant turn
        /// (there is nothing for the model to answer).</exception>
        public async Task<List<Message>> ResumeAsync(IEnumerable<Message> conversation, int? maxIterations = null, CancellationToken cancellationToken = default)
            => (await ResumeWithOutcomeAsync(conversation, maxIterations, cancellationToken)).Conversation;

        /// <summary>Like <see cref="ResumeAsync"/>, returning how the run ended as well (TASK-660).</summary>
        /// <exception cref="ArgumentException">As <see cref="ResumeAsync"/>.</exception>
        public async Task<AgentRunResult> ResumeWithOutcomeAsync(IEnumerable<Message> conversation, int? maxIterations = null, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(conversation);

            var copy = new List<Message>(conversation);
            if (copy.Count == 0)
                throw new ArgumentException("Cannot resume from an empty conversation.", nameof(conversation));
            if (copy[^1].Role == "assistant")
                throw new ArgumentException("Cannot resume from a conversation ending in an assistant turn; use ContinueAsync to add a user message.", nameof(conversation));

            return await RunWithHistoryAsync(copy, maxIterations, cancellationToken);
        }

        private async Task<AgentRunResult> RunWithHistoryAsync(List<Message> conversation, int? maxIterations = null, CancellationToken cancellationToken = default)
        {
            return await RunLoopAsync(conversation, _options.EnableStreaming, Hooks, maxIterations, cancellationToken);
        }

        // The only run loop — streaming and sync share it so hooks and the token cannot drift between paths.
        private async Task<AgentRunResult> RunLoopAsync(List<Message> conversation, bool streaming, IAgentHooks? hooks, int? maxIterations, CancellationToken cancellationToken)
        {
            var maxIter = maxIterations ?? _options.MaxIterations;
            // SH-L160: zero or fewer iterations returned the seed conversation with no model call and no signal.
            if (maxIter < 1)
                throw new ArgumentOutOfRangeException(nameof(maxIterations), maxIter, "A run needs at least one iteration.");

            // TASK-1105: one window per run, so the trimmed copy keeps its start across calls (prompt caching).
            var window = new ConversationWindow(_options.MaxConversationCharacters);

            for (var iteration = 1; iteration <= maxIter; iteration++)
            {
                var systemPrompt = SystemPrompt;
                var streamThisCall = streaming && iteration == 1;

                if (hooks != null && await StoppedByIterationHookAsync(hooks, conversation, iteration, maxIter, streamThisCall, systemPrompt, cancellationToken) is { } hookStop)
                    return hookStop;

                cancellationToken.ThrowIfCancellationRequested();

                if (_options.Verbose)
                    SendMessage("info", $"ITERATION {iteration}{(streamThisCall ? " (streaming)" : "")}");

                // The model gets the window's copy; the run's conversation keeps every message (TASK-1105).
                var sent = window.Prepare(conversation);
                if (_options.Verbose && window.LeftOut > 0)
                    SendMessage("info", $"Conversation over its budget: {window.LeftOut} earlier message(s) not sent");
                if (window.OverBudget)
                    SendMessage("warning", $"The conversation sent is over its budget of {_options.MaxConversationCharacters} characters even after leaving out what can be left out.");
                var response = streamThisCall
                    ? await GetStreamingResponseOrFallbackAsync(conversation, sent, systemPrompt, cancellationToken)
                    : await GetSyncResponseAsync(conversation, sent, systemPrompt, cancellationToken);

                if (_options.Verbose)
                    SendMessage("info", $"Stop reason: {response.StopReason}");

                conversation.Add(new Message { Role = "assistant", Content = response.Content });

                var result = await HandleResponse(response, conversation, iteration, maxIter, hooks, cancellationToken);
                if (result != null)
                    return result;
            }

            // Not reached today: the last iteration's tool_use turn already ends the run as MaxIterationsReached. Kept so
            // the loop's own exit answers the same way if that changes.
            if (_options.Verbose)
                SendMessage("warning", $"Maximum iterations ({maxIter}) reached.");

            return new AgentRunResult(conversation, AgentRunOutcome.MaxIterationsReached);
        }

        // Null when the run goes on; otherwise the StoppedByHook result.
        private async Task<AgentRunResult?> StoppedByIterationHookAsync(IAgentHooks hooks, List<Message> conversation, int iteration, int maxIter,
            bool streamThisCall, string systemPrompt, CancellationToken cancellationToken)
        {
            var context = new AgentIterationContext(iteration, maxIter, streamThisCall, systemPrompt, conversation.AsReadOnly(), cancellationToken);
            await InvokeHookAsync(nameof(IAgentHooks.OnIterationStartingAsync), iteration, () => hooks.OnIterationStartingAsync(context));

            foreach (var message in context.PendingMessages)
                conversation.Add(new Message { Role = "user", Content = message });

            if (!context.StopRequested)
                return null;

            if (_options.Verbose)
                SendMessage("info", $"Run stopped by hook at iteration {iteration}{(context.StopReason is null ? "" : $": {context.StopReason}")}");
            return new AgentRunResult(conversation, AgentRunOutcome.StoppedByHook, Detail: context.StopReason);
        }

        // The tools are chosen from the whole conversation (a tool it already used stays offered); the messages are what the
        // window sends.
        private async Task<LlmResponse> GetSyncResponseAsync(List<Message> conversation, List<Message> sent, string systemPrompt, CancellationToken cancellationToken)
        {
            var response = await _llmProvider.SendMessageAsync(sent, ToolsForCall(conversation), systemPrompt, cancellationToken);
            _options.OnLlmResponseReceived?.Invoke();
            return response;
        }

        // StreamingFallbackToSync covers the streaming REQUEST only — opening the stream and reading it —
        // and retries that one model call without streaming. It used to wrap the whole run, so a failure
        // in a later iteration or a throwing tool replayed the run from the start and every tool that had
        // already executed ran a second time (TASK-544). Nothing is appended to the conversation until a
        // response is in hand, so there is no partial turn to roll back.
        private async Task<LlmResponse> GetStreamingResponseOrFallbackAsync(List<Message> conversation, List<Message> sent, string systemPrompt, CancellationToken cancellationToken)
        {
            try
            {
                return await GetStreamingResponseAsync(conversation, sent, systemPrompt, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException && _options.StreamingFallbackToSync)
            {
                SendMessage("warning", $"Streaming failed: {ex.Message}. Falling back to synchronous mode.");
            }

            return await GetSyncResponseAsync(conversation, sent, systemPrompt, cancellationToken);
        }

        private async Task<LlmResponse> GetStreamingResponseAsync(List<Message> conversation, List<Message> sent, string systemPrompt, CancellationToken cancellationToken)
        {
            // await using disposes the streaming response — and its underlying HTTP
            // connection (LlmStreamingResponse.Resource) — even if enumeration is abandoned
            // early by an exception or cancellation (CR-M003).
            await using var streamingResponse = await _llmProvider.SendMessageStreamingAsync(sent, ToolsForCall(conversation), systemPrompt, cancellationToken);

            if (!string.IsNullOrEmpty(streamingResponse.Error))
            {
                SendMessage("error", $"Streaming error: {streamingResponse.Error}");
                throw new InvalidOperationException($"Streaming failed: {streamingResponse.Error}");
            }

            var fullText = new System.Text.StringBuilder();
            var stream = await streamingResponse.GetStreamAsync();

            await foreach (var chunk in stream.WithCancellation(cancellationToken))
            {
                fullText.Append(chunk);
                SendMessage("assistant_stream", chunk);
            }

            // SH-L156: a response is "received" once the stream completed. It was raised before any token, also for a stream
            // that failed, and then again by the sync fallback for the same turn.
            _options.OnLlmResponseReceived?.Invoke();

            return streamingResponse.FinalResponse ?? new LlmResponse
            {
                StopReason = streamingResponse.StopReason ?? "end_turn",
                Content = new List<ContentBlock>
                {
                    new ContentBlock { Type = "text", Text = fullText.ToString() }
                }
            };
        }

        // Wraps every hook call: cancellation passes through, anything else becomes an
        // AgentHookException so it ends the run and is never mistaken for a streaming failure.
        private static async ValueTask InvokeHookAsync(string hookName, int iteration, Func<ValueTask> call, Exception? toolException = null)
        {
            try
            {
                await call();
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new AgentHookException(hookName, iteration, ex, toolException);
            }
        }

        // Returns how the run ended when this turn ends it, null to continue. This is the one place each terminal path is
        // decided, so the outcome is set here rather than re-derived by a caller (TASK-660; the former bool? only said "stop").
        private async Task<AgentRunResult?> HandleResponse(LlmResponse response, List<Message> conversation, int iteration, int maxIter, IAgentHooks? hooks, CancellationToken cancellationToken = default)
        {
            switch (response.StopReason)
            {
                case "tool_use":
                    return await HandleToolUse(response, conversation, iteration, maxIter, hooks, cancellationToken);

                case "end_turn":
                    foreach (var block in (response.Content ?? Enumerable.Empty<ContentBlock>()).Where(b => b.Type == "text"))
                        SendMessage("assistant_final", block.Text ?? "");
                    return new AgentRunResult(conversation, AgentRunOutcome.Completed, StopReason: response.StopReason);

                case "error":
                    var actualError = response.ErrorMessage ?? "Unknown LLM error";
                    SendMessage("error", $"LLM request failed: {actualError}");
                    EnsureErrorContent(response, conversation, $"Error: LLM request failed: {actualError}");
                    return new AgentRunResult(conversation, AgentRunOutcome.LlmFailed, response.Failure, response.StopReason, actualError);

                case "NotConfigured":
                    SendMessage("error", $"Provider '{_llmProvider.Name}' is not properly configured.");
                    EnsureErrorContent(response, conversation, $"Error: Provider '{_llmProvider.Name}' is not properly configured.");
                    return new AgentRunResult(conversation, AgentRunOutcome.NotConfigured, response.Failure, response.StopReason, response.ErrorMessage);

                case "max_tokens":
                    // Not an error the conversation should spell out (TASK-160 keeps a truncated turn as it came): the result says it.
                    if (_options.Verbose)
                        SendMessage("warning", "The model's output was cut off by its token limit. Stopping.");
                    return new AgentRunResult(conversation, AgentRunOutcome.Truncated, StopReason: response.StopReason);

                default:
                    // The conversation is left as it was (no injected "Error:" text, whatever Verbose is): callers that read
                    // the conversation see what they saw before. The stop reason travels on the result instead.
                    if (_options.Verbose)
                        SendMessage("warning", $"Unexpected stop reason: {response.StopReason ?? "unknown"}. Stopping.");
                    return new AgentRunResult(conversation, AgentRunOutcome.UnexpectedStop, StopReason: response.StopReason);
            }
        }

        private async Task<AgentRunResult?> HandleToolUse(LlmResponse response, List<Message> conversation, int iteration, int maxIter, IAgentHooks? hooks, CancellationToken cancellationToken = default)
        {
            var toolResults = new List<object>();
            var errorCount = 0;

            // SH-M154: a tool_use stop with no tool_use block has nothing to answer. Appending its (empty) tool_result turn
            // produced a user message with an empty content array, which providers reject on the next call.
            var toolUses = (response.Content ?? Enumerable.Empty<ContentBlock>()).Where(b => b.Type == "tool_use").ToList();
            if (toolUses.Count == 0)
            {
                SendMessage("warning", "The model stopped for a tool call but sent none; ending the run.");
                foreach (var text in (response.Content ?? []).Where(b => b.Type == "text"))
                    SendMessage("assistant_final", text.Text ?? "");
                return new AgentRunResult(conversation, AgentRunOutcome.MissingToolCall, StopReason: response.StopReason);
            }

            foreach (var block in toolUses)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var toolName = block.Name ?? "";
                var toolUseId = block.Id ?? "";
                var input = block.Input ?? [];
                var readOnlyInput = new ReadOnlyDictionary<string, object>(input);

                var toolCallMsg = $"Tool: {block.Name}\nInput: {JsonSerializer.Serialize(block.Input)}";
                SendMessage("tool_call", toolCallMsg);

                if (hooks != null)
                    await InvokeHookAsync(nameof(IAgentHooks.OnToolCallStartingAsync), iteration,
                        () => hooks.OnToolCallStartingAsync(new ToolCallStarted(iteration, toolUseId, toolName, readOnlyInput) { InputError = block.InputError }, cancellationToken));

                var tool = _tools.FirstOrDefault(t => t.Name == block.Name);
                var startedAt = Stopwatch.GetTimestamp();
                string? result = null;
                Exception? toolException = null;
                try
                {
                    // TASK-1107: arguments that did not parse are never run, with no arguments or made-up ones; the model is told
                    // what failed and asked for the call again, and the run goes on with the reply's other calls.
                    // An unknown tool is said first: asking to resend arguments for a tool that does not exist misleads (review).
                    result = tool == null
                        ? $"Error: Unknown tool '{block.Name}'"
                        : block.InputError != null
                            ? UnparsedArgumentsResult(block)
                            : await tool.ExecuteAsync(_options.WorkingDirectory, input, cancellationToken);
                }
                catch (Exception ex) when (hooks != null)
                {
                    toolException = ex;
                }
                var duration = Stopwatch.GetElapsedTime(startedAt);
                // TASK-1100: no tool result exceeds the cap the model is given, a custom tool's included (the built-in tools
                // cut themselves first, with a more specific note).
                if (result != null)
                    result = ToolOutput.Cap(result, _options.MaxToolResultCharacters);

                var isError = toolException != null || result!.StartsWith("Error:", StringComparison.OrdinalIgnoreCase);

                if (hooks != null)
                {
                    var finished = new ToolCallFinished(iteration, toolUseId, toolName, readOnlyInput, result, tool != null, isError, toolException, duration)
                    {
                        InputError = block.InputError,
                    };
                    await InvokeHookAsync(nameof(IAgentHooks.OnToolCallFinishedAsync), iteration,
                        () => hooks.OnToolCallFinishedAsync(finished, cancellationToken), toolException);
                }

                if (toolException != null)
                    ExceptionDispatchInfo.Capture(toolException).Throw();

                if (isError)
                    errorCount++;

                var preview = result!.Length > 500 ? string.Concat(result.AsSpan(0, 500), "...") : result;
                SendMessage("tool_result", $"Result from {block.Name}:\n{preview}");

                toolResults.Add(new
                {
                    type = "tool_result",
                    tool_use_id = block.Id,
                    content = result
                });
            }

            conversation.Add(new Message { Role = "user", Content = toolResults });

            var hasTextContent = (response.Content ?? []).Any(b => b.Type == "text" && !string.IsNullOrWhiteSpace(b.Text));
            if (hasTextContent && _options.Verbose)
            {
                foreach (var block in (response.Content ?? []).Where(b => b.Type == "text"))
                    SendMessage("assistant", block.Text ?? "");
            }

            if (iteration >= maxIter)
            {
                SendMessage("warning", $"Maximum iterations ({maxIter}) reached. Task may be incomplete.");
                return new AgentRunResult(conversation, AgentRunOutcome.MaxIterationsReached, StopReason: response.StopReason);
            }

            // "All tool executions failed" — derived from the error counter tracked in the loop
            // above rather than reflecting over the anonymous toolResults objects (CR-L003).
            if (toolResults.Count > 0 && errorCount == toolResults.Count && _options.Verbose)
                SendMessage("warning", "All tool executions failed. Giving agent one final response...");

            return null; // continue loop
        }

        private static string UnparsedArgumentsResult(ContentBlock block)
            => $"Error: the arguments of this {block.Name} call are not valid JSON ({block.InputError}), so the tool was not run. "
               + "Send the call again with its arguments as one valid JSON object."
               + (string.IsNullOrEmpty(block.RawInput) ? "" : $"\nThe arguments received:\n{block.RawInput}");

        private static void EnsureErrorContent(LlmResponse response, List<Message> conversation, string errorText)
        {
            if (response.Content == null || response.Content.Count == 0 || !response.Content.Any(b => b.Type == "text"))
            {
                response.Content ??= new List<ContentBlock>();
                response.Content.Add(new ContentBlock { Type = "text", Text = errorText });
                conversation[^1] = new Message { Role = "assistant", Content = response.Content };
            }
        }
    }
}
