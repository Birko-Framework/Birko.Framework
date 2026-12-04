using Birko.AI.Models;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Runtime.CompilerServices;

namespace Birko.AI.Telemetry
{
    /// <summary>
    /// The span and metrics of one LLM provider call (TASK-1063), started by <c>LlmProviderBase</c>'s public send methods
    /// around the provider's <c>*CoreAsync</c>, so every provider is covered and none can leave it out. Records names,
    /// counts and failure kinds only, never prompt or response text.
    /// </summary>
    internal sealed class LlmCall
    {
        private static readonly ActivitySource Source = new(LlmTelemetryConventions.SourceName);
        private static readonly Meter Meter = new(LlmTelemetryConventions.MeterName);

        private static readonly Histogram<double> Duration = Meter.CreateHistogram<double>(
            LlmTelemetryConventions.OperationDurationMetric, "s", "Duration of an LLM provider call, retries included");

        private static readonly Histogram<long> Tokens = Meter.CreateHistogram<long>(
            LlmTelemetryConventions.TokenUsageMetric, "{token}", "Tokens used by an LLM provider call");

        private static readonly Counter<long> Errors = Meter.CreateCounter<long>(
            LlmTelemetryConventions.ErrorCountMetric, "{call}", "LLM provider calls that failed");

        private readonly Activity? _activity;
        private readonly long _started = Stopwatch.GetTimestamp();
        private readonly string _provider;
        private readonly string? _requestModel;
        private readonly bool _streaming;
        private int _ended;

        private LlmCall(string provider, string? requestModel, bool streaming)
        {
            _provider = provider;
            _requestModel = string.IsNullOrWhiteSpace(requestModel) ? null : requestModel;
            _streaming = streaming;

            _activity = Source.StartActivity(
                _requestModel == null ? LlmTelemetryConventions.ChatOperation : $"{LlmTelemetryConventions.ChatOperation} {_requestModel}",
                ActivityKind.Client);
            if (_activity == null)
                return;

            _activity.SetTag(LlmTelemetryConventions.OperationNameTag, LlmTelemetryConventions.ChatOperation);
            _activity.SetTag(LlmTelemetryConventions.ProviderNameTag, _provider);
            if (_requestModel != null)
                _activity.SetTag(LlmTelemetryConventions.RequestModelTag, _requestModel);
            _activity.SetTag(LlmTelemetryConventions.StreamingTag, _streaming);
        }

        /// <summary>Starts the span. The caller ends it with exactly one of the methods below (repeats are ignored).</summary>
        public static LlmCall Start(string provider, string? requestModel, bool streaming) => new(provider, requestModel, streaming);

        /// <summary>Ends the call from what it returned: a failure when <paramref name="failure"/> is set.</summary>
        public void End(TokenUsage? usage, string? stopReason, LlmFailure? failure)
        {
            if (Interlocked.Exchange(ref _ended, 1) != 0)
                return;

            var tags = CommonTags();
            if (usage?.Model is { Length: > 0 } responseModel)
            {
                _activity?.SetTag(LlmTelemetryConventions.ResponseModelTag, responseModel);
                tags.Add(LlmTelemetryConventions.ResponseModelTag, responseModel);
            }

            if (!string.IsNullOrEmpty(stopReason))
                _activity?.SetTag(LlmTelemetryConventions.FinishReasonsTag, new[] { stopReason });

            if (usage != null)
            {
                _activity?.SetTag(LlmTelemetryConventions.InputTokensTag, usage.PromptTokens);
                _activity?.SetTag(LlmTelemetryConventions.OutputTokensTag, usage.CompletionTokens);

                var input = tags;
                input.Add(LlmTelemetryConventions.TokenTypeTag, LlmTelemetryConventions.InputTokenType);
                Tokens.Record(usage.PromptTokens, input);

                var output = tags;
                output.Add(LlmTelemetryConventions.TokenTypeTag, LlmTelemetryConventions.OutputTokenType);
                Tokens.Record(usage.CompletionTokens, output);
            }

            Finish(tags, failure == null ? null : failure.Kind.ToString());
        }

        /// <summary>Ends the call as failed because it threw (a caller's cancellation included).</summary>
        public void Fail(Exception exception)
        {
            if (Interlocked.Exchange(ref _ended, 1) != 0)
                return;

            Finish(CommonTags(), exception.GetType().FullName ?? exception.GetType().Name);
        }

        /// <summary>
        /// Wraps a streaming response so the call ends when its stream ends: its usage and stop reason are read then.
        /// A response that failed before any stream existed (its <c>Error</c> set) ends the call at once; one disposed
        /// without its stream being read ends it as it stands.
        /// </summary>
        public LlmStreamingResponse Observe(LlmStreamingResponse response, bool configured)
        {
            if (response.Error != null)
            {
                End(response.Usage, response.StopReason,
                    response.FinalResponse?.Failure ?? (configured ? LlmFailure.Unknown : new LlmFailure(LlmFailureKind.NotConfigured)));
                return response;
            }

            var open = response.GetStreamAsync;
            response.GetStreamAsync = async () =>
            {
                IAsyncEnumerable<string> stream;
                try
                {
                    stream = await open().ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    Fail(ex);
                    throw;
                }

                return Watch(stream, response);
            };
            response.Resource = new EndOnDispose(this, response, response.Resource);
            return response;
        }

        private async IAsyncEnumerable<string> Watch(IAsyncEnumerable<string> stream, LlmStreamingResponse response,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var enumerator = stream.GetAsyncEnumerator(cancellationToken);
            try
            {
                while (true)
                {
                    string chunk;
                    try
                    {
                        if (!await enumerator.MoveNextAsync().ConfigureAwait(false))
                            break;
                        chunk = enumerator.Current;
                    }
                    catch (Exception ex)
                    {
                        Fail(ex);
                        throw;
                    }

                    yield return chunk;
                }

                EndFrom(response);
            }
            finally
            {
                await enumerator.DisposeAsync().ConfigureAwait(false);
                // A consumer that stopped reading early: end with what the response holds so far.
                EndFrom(response);
            }
        }

        private void EndFrom(LlmStreamingResponse response)
        {
            var final = response.FinalResponse;
            End(response.Usage ?? final?.Usage, response.StopReason ?? final?.StopReason, final?.Failure);
        }

        private TagList CommonTags()
        {
            var tags = new TagList
            {
                { LlmTelemetryConventions.OperationNameTag, LlmTelemetryConventions.ChatOperation },
                { LlmTelemetryConventions.ProviderNameTag, _provider },
                { LlmTelemetryConventions.StreamingTag, _streaming },
            };
            if (_requestModel != null)
                tags.Add(LlmTelemetryConventions.RequestModelTag, _requestModel);
            return tags;
        }

        private void Finish(TagList tags, string? errorType)
        {
            if (errorType != null)
            {
                tags.Add(LlmTelemetryConventions.ErrorTypeTag, errorType);
                Errors.Add(1, tags);
                _activity?.SetTag(LlmTelemetryConventions.ErrorTypeTag, errorType);
                _activity?.SetStatus(ActivityStatusCode.Error, errorType);
            }

            Duration.Record(Stopwatch.GetElapsedTime(_started).TotalSeconds, tags);
            _activity?.Stop();
        }

        private sealed class EndOnDispose(LlmCall call, LlmStreamingResponse response, IDisposable? inner) : IDisposable
        {
            public void Dispose()
            {
                try
                {
                    inner?.Dispose();
                }
                finally
                {
                    call.EndFrom(response);
                }
            }
        }
    }
}
