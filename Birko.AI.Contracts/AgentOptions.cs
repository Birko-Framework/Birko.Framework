namespace Birko.AI
{
    /// <summary>
    /// Configuration options for agent behavior.
    /// </summary>
    public class AgentOptions
    {
        /// <summary>
        /// Enable/disable interactive mode (user prompts). Default: true
        /// </summary>
        public bool Interactive { get; set; } = true;

        /// <summary>
        /// Maximum number of iterations for agent execution. Default: 10
        /// </summary>
        public int MaxIterations { get; set; } = 10;

        /// <summary>
        /// Maximum iterations allowed per plan step. Prevents one step from consuming entire budget.
        /// Default: 10
        /// </summary>
        public int MaxIterationsPerStep { get; set; } = 10;

        /// <summary>
        /// Enable verbose logging output. Default: true
        /// </summary>
        public bool Verbose { get; set; } = true;

        /// <summary>
        /// Working directory for agent operations.
        /// </summary>
        public string WorkingDirectory { get; set; } = "./";

        /// <summary>
        /// Timeout for interactive prompts in seconds. Default: 300 (5 minutes)
        /// </summary>
        public int PromptTimeout { get; set; } = 300;

        /// <summary>
        /// Default response for prompts in non-interactive mode.
        /// If null or empty, prompts will return an error in non-interactive mode.
        /// </summary>
        public string? DefaultPromptResponse { get; set; }

        /// <summary>
        /// Model thinking/reasoning depth level. Higher values encourage deeper reasoning.
        /// Range: 0-10, Default: 5
        /// </summary>
        public int ModelDepth { get; set; } = 5;

        /// <summary>
        /// External paths (outside workspace) that are allowed for file operations.
        /// </summary>
        public List<string> AllowedExternalPaths { get; set; } = new();

        /// <summary>
        /// Enable streaming mode for LLM responses. Default: false
        /// </summary>
        public bool EnableStreaming { get; set; } = false;

        /// <summary>
        /// When the streaming request (iteration 1's model call) fails, retry that one call without
        /// streaming and continue the run. Covers the streaming request only: a later iteration, a tool
        /// or a hook that fails is never retried, so no tool runs twice (TASK-544). Default: true
        /// </summary>
        public bool StreamingFallbackToSync { get; set; } = true;

        /// <summary>
        /// Optional callback invoked after each successful LLM response.
        /// </summary>
        public Action? OnLlmResponseReceived { get; set; }

        /// <summary>
        /// The most characters one tool result may carry to the model (TASK-1100, the user's decision): a longer one is cut,
        /// with a note saying so and how to get the rest (a page of <c>read_file</c>, a narrower search). One unbounded
        /// result overflowed the context and failed the run (DraCode TASK-296). 0 = unlimited. Default: 30,000.
        /// </summary>
        public int MaxToolResultCharacters { get; set; } = DefaultMaxToolResultCharacters;

        /// <summary>The default for <see cref="MaxToolResultCharacters"/>: about 8k tokens.</summary>
        public const int DefaultMaxToolResultCharacters = 30_000;

        /// <summary>
        /// The most characters of conversation sent to the model on one call (TASK-1105, from DraCode TASK-296): a long run
        /// sent its whole conversation every turn until the provider refused it. Over the budget, the agent sends a copy
        /// that keeps the first user message (with a note of what was left out) and a tail starting at an assistant turn,
        /// so a tool call is never sent without its result; the copy is cut down to three quarters of the budget at a time,
        /// so its start stays the same for several calls and prompt caching holds. The run's conversation keeps everything.
        /// Measured as each message's JSON. 0 = off.
        /// </summary>
        public int MaxConversationCharacters { get; set; } = DefaultMaxConversationCharacters;

        /// <summary>The default for <see cref="MaxConversationCharacters"/>.</summary>
        public const int DefaultMaxConversationCharacters = 0;

        /// <summary>
        /// Directory names <c>list_files</c> and <c>search_code</c> do not walk into unless a call asks
        /// (<c>include_ignored</c>) or targets one directly (TASK-1100). Default: <c>.git</c>, <c>node_modules</c>,
        /// <c>bin</c>, <c>obj</c>.
        /// </summary>
        public List<string> IgnoredDirectories { get; set; } = new(DefaultIgnoredDirectories);

        /// <summary>The default for <see cref="IgnoredDirectories"/>.</summary>
        public static readonly IReadOnlyList<string> DefaultIgnoredDirectories = [".git", "node_modules", "bin", "obj"];

        public AgentOptions Clone()
        {
            return new AgentOptions
            {
                Interactive = Interactive,
                MaxIterations = MaxIterations,
                MaxIterationsPerStep = MaxIterationsPerStep,
                Verbose = Verbose,
                WorkingDirectory = WorkingDirectory,
                PromptTimeout = PromptTimeout,
                DefaultPromptResponse = DefaultPromptResponse,
                ModelDepth = ModelDepth,
                AllowedExternalPaths = new List<string>(AllowedExternalPaths),
                EnableStreaming = EnableStreaming,
                StreamingFallbackToSync = StreamingFallbackToSync,
                OnLlmResponseReceived = OnLlmResponseReceived,
                MaxToolResultCharacters = MaxToolResultCharacters,
                MaxConversationCharacters = MaxConversationCharacters,
                IgnoredDirectories = new List<string>(IgnoredDirectories)
            };
        }

        public void Merge(AgentOptions? other)
        {
            if (other == null) return;

            // SH-M171: a value the other instance left at its default is "not set" and does not override, like the
            // guarded reference fields; scalars used to be copied unconditionally, so merging options that set only a
            // working directory reset MaxIterations, Verbose, Interactive and PromptTimeout to their defaults. The cost:
            // Merge cannot set a field back to its default value — assign it directly for that.
            var defaults = new AgentOptions();
            if (other.Interactive != defaults.Interactive) Interactive = other.Interactive;
            if (other.MaxIterations != defaults.MaxIterations) MaxIterations = other.MaxIterations;
            if (other.MaxIterationsPerStep != defaults.MaxIterationsPerStep) MaxIterationsPerStep = other.MaxIterationsPerStep;
            if (other.Verbose != defaults.Verbose) Verbose = other.Verbose;
            if (!string.IsNullOrEmpty(other.WorkingDirectory) && other.WorkingDirectory != defaults.WorkingDirectory)
                WorkingDirectory = other.WorkingDirectory;
            if (other.PromptTimeout != defaults.PromptTimeout) PromptTimeout = other.PromptTimeout;
            if (other.DefaultPromptResponse != null)
                DefaultPromptResponse = other.DefaultPromptResponse;
            if (other.ModelDepth != defaults.ModelDepth) ModelDepth = other.ModelDepth;
            if (other.AllowedExternalPaths.Count > 0)
                AllowedExternalPaths = new List<string>(other.AllowedExternalPaths);
            if (other.EnableStreaming != defaults.EnableStreaming) EnableStreaming = other.EnableStreaming;
            if (other.StreamingFallbackToSync != defaults.StreamingFallbackToSync) StreamingFallbackToSync = other.StreamingFallbackToSync;
            if (other.OnLlmResponseReceived != null)
                OnLlmResponseReceived = other.OnLlmResponseReceived;
            if (other.MaxToolResultCharacters != defaults.MaxToolResultCharacters)
                MaxToolResultCharacters = other.MaxToolResultCharacters;
            if (other.MaxConversationCharacters != defaults.MaxConversationCharacters)
                MaxConversationCharacters = other.MaxConversationCharacters;
            if (!other.IgnoredDirectories.SequenceEqual(defaults.IgnoredDirectories))
                IgnoredDirectories = new List<string>(other.IgnoredDirectories);
        }

        public static AgentOptions FromDictionary(Dictionary<string, string> config)
        {
            ArgumentNullException.ThrowIfNull(config);
            var options = new AgentOptions();

            // Use TryParse throughout so a malformed config value (e.g. maxIterations="ten")
            // is skipped rather than throwing FormatException out of this otherwise-tolerant
            // factory (it already skips absent keys) (CR-L005).
            if (config.TryGetValue("interactive", out var interactive) && bool.TryParse(interactive, out var interactiveVal))
                options.Interactive = interactiveVal;
            if (config.TryGetValue("maxIterations", out var maxIterations) && int.TryParse(maxIterations, out var maxIterationsVal))
                options.MaxIterations = maxIterationsVal;
            if (config.TryGetValue("maxIterationsPerStep", out var maxIterationsPerStep) && int.TryParse(maxIterationsPerStep, out var maxIterationsPerStepVal))
                options.MaxIterationsPerStep = maxIterationsPerStepVal;
            if (config.TryGetValue("verbose", out var verbose) && bool.TryParse(verbose, out var verboseVal))
                options.Verbose = verboseVal;
            // SH-L162: an empty value replaced the "./" default with "", and every file tool then failed.
            if (config.TryGetValue("workingDirectory", out var workingDirectory) && !string.IsNullOrWhiteSpace(workingDirectory))
                options.WorkingDirectory = workingDirectory;
            if (config.TryGetValue("promptTimeout", out var promptTimeout) && int.TryParse(promptTimeout, out var promptTimeoutVal))
                options.PromptTimeout = promptTimeoutVal;
            if (config.TryGetValue("defaultPromptResponse", out var defaultPromptResponse))
                options.DefaultPromptResponse = defaultPromptResponse;
            if (config.TryGetValue("modelDepth", out var modelDepth) && int.TryParse(modelDepth, out var modelDepthVal))
                options.ModelDepth = modelDepthVal;
            if (config.TryGetValue("allowedExternalPaths", out var allowedExternalPaths))
                options.AllowedExternalPaths = allowedExternalPaths.Length == 0
                    ? new List<string>()
                    : new List<string>(allowedExternalPaths.Split('\n'));
            if (config.TryGetValue("enableStreaming", out var enableStreaming) && bool.TryParse(enableStreaming, out var enableStreamingVal))
                options.EnableStreaming = enableStreamingVal;
            if (config.TryGetValue("streamingFallbackToSync", out var streamingFallbackToSync) && bool.TryParse(streamingFallbackToSync, out var streamingFallbackToSyncVal))
                options.StreamingFallbackToSync = streamingFallbackToSyncVal;
            if (config.TryGetValue("maxToolResultCharacters", out var maxToolResult) && int.TryParse(maxToolResult, out var maxToolResultVal))
                options.MaxToolResultCharacters = maxToolResultVal;
            if (config.TryGetValue("maxConversationCharacters", out var maxConversation) && int.TryParse(maxConversation, out var maxConversationVal))
                options.MaxConversationCharacters = maxConversationVal;
            if (config.TryGetValue("ignoredDirectories", out var ignored))
                options.IgnoredDirectories = ignored.Length == 0 ? new List<string>() : new List<string>(ignored.Split('\n'));

            return options;
        }

        public Dictionary<string, string> ToDictionary()
        {
            var dict = new Dictionary<string, string>
            {
                ["interactive"] = Interactive.ToString(),
                ["maxIterations"] = MaxIterations.ToString(),
                ["maxIterationsPerStep"] = MaxIterationsPerStep.ToString(),
                ["verbose"] = Verbose.ToString(),
                ["workingDirectory"] = WorkingDirectory,
                ["promptTimeout"] = PromptTimeout.ToString(),
                ["modelDepth"] = ModelDepth.ToString(),
                ["allowedExternalPaths"] = string.Join('\n', AllowedExternalPaths),
                ["enableStreaming"] = EnableStreaming.ToString(),
                ["streamingFallbackToSync"] = StreamingFallbackToSync.ToString(),
                ["maxToolResultCharacters"] = MaxToolResultCharacters.ToString(),
                ["maxConversationCharacters"] = MaxConversationCharacters.ToString(),
                ["ignoredDirectories"] = string.Join('\n', IgnoredDirectories)
            };

            if (DefaultPromptResponse != null)
                dict["defaultPromptResponse"] = DefaultPromptResponse;

            return dict;
        }
    }
}
