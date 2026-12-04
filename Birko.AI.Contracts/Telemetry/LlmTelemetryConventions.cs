namespace Birko.AI.Telemetry
{
    /// <summary>
    /// The names Birko.AI's LLM provider calls are traced and measured under (TASK-1063). The tag and metric names follow
    /// the OpenTelemetry GenAI semantic conventions; the source and meter are Birko's own. A host collects them with
    /// <c>AddSource(SourceName)</c> / <c>AddMeter(MeterName)</c>, which <c>AddBirkoOpenTelemetry</c> does.
    /// No prompt or response text is ever recorded: it can carry secrets.
    /// </summary>
    public static class LlmTelemetryConventions
    {
        /// <summary>The <see cref="System.Diagnostics.ActivitySource"/> of LLM provider calls.</summary>
        public const string SourceName = "Birko.AI";

        /// <summary>The <see cref="System.Diagnostics.Metrics.Meter"/> of LLM provider calls.</summary>
        public const string MeterName = "Birko.AI";

        /// <summary>The value of <see cref="OperationNameTag"/> for a chat request (the only kind Birko.AI makes).</summary>
        public const string ChatOperation = "chat";

        // ── Metrics ──

        /// <summary>Histogram, seconds: one call, retries included; for streaming, until the stream ends.</summary>
        public const string OperationDurationMetric = "gen_ai.client.operation.duration";

        /// <summary>Histogram, tokens, tagged <see cref="TokenTypeTag"/> = input or output; recorded when the provider reported usage.</summary>
        public const string TokenUsageMetric = "gen_ai.client.token.usage";

        /// <summary>Counter: calls that failed, tagged <see cref="ErrorTypeTag"/>.</summary>
        public const string ErrorCountMetric = "birko.ai.client.errors";

        // ── Tags ──

        public const string OperationNameTag = "gen_ai.operation.name";

        /// <summary>The provider's <c>ILlmProvider.Name</c>, as given (e.g. "Claude", "OpenAI").</summary>
        public const string ProviderNameTag = "gen_ai.provider.name";

        /// <summary>The model (or Azure deployment) the provider was configured with.</summary>
        public const string RequestModelTag = "gen_ai.request.model";

        /// <summary>The model the provider says answered, from <c>TokenUsage.Model</c>.</summary>
        public const string ResponseModelTag = "gen_ai.response.model";

        public const string InputTokensTag = "gen_ai.usage.input_tokens";

        public const string OutputTokensTag = "gen_ai.usage.output_tokens";

        /// <summary>The response's stop reason, as a one-element array.</summary>
        public const string FinishReasonsTag = "gen_ai.response.finish_reasons";

        public const string TokenTypeTag = "gen_ai.token.type";

        public const string InputTokenType = "input";

        public const string OutputTokenType = "output";

        /// <summary>
        /// On a failed call: the <c>LlmFailureKind</c> (e.g. "RateLimited", "Unauthorized"), or the exception's type name
        /// when the call threw (a caller's cancellation included).
        /// </summary>
        public const string ErrorTypeTag = "error.type";

        /// <summary>True for <c>SendMessageStreamingAsync</c>.</summary>
        public const string StreamingTag = "birko.ai.streaming";
    }
}
