using Birko.AI.Models;
using Birko.AI.Telemetry;
using Birko.AI.Tools;
using FluentAssertions;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Net;
using Xunit;

namespace Birko.AI.Providers.Tests;

/// <summary>
/// TASK-1063, for DraCode's TASK-124 (Birko telemetry in the Aspire dashboard). Every LLM provider call is one
/// <c>chat</c> span (retries included; for streaming, until the stream ends) with GenAI tags, plus a duration
/// histogram, a token histogram and an error counter, all under "Birko.AI". No prompt or response text is recorded.
/// Each test gives its provider a model name of its own and reads only the spans and measurements carrying it, so
/// tests running in parallel do not see each other's calls.
/// </summary>
public sealed class Task1063LlmTelemetryTests : IDisposable
{
    private const string Secret = "sk-SECRET-in-the-prompt";
    private static readonly List<Message> Prompt = [new() { Role = "user", Content = $"my key is {Secret}" }];
    private static readonly RetryPolicy FastRetry = new() { MaxRetries = 2, BaseDelay = TimeSpan.FromMilliseconds(1), MaxDelay = TimeSpan.FromMilliseconds(1), AddJitter = false };

    private readonly string _model = "model-" + Guid.NewGuid().ToString("N");
    private readonly ConcurrentQueue<Activity> _spans = new();
    private readonly ConcurrentQueue<(string Instrument, double Value, Dictionary<string, object?> Tags)> _measurements = new();
    private readonly ActivityListener _activities;
    private readonly MeterListener _meters;

    public Task1063LlmTelemetryTests()
    {
        _activities = new ActivityListener
        {
            ShouldListenTo = s => s.Name == LlmTelemetryConventions.SourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = a =>
            {
                if (Equals(a.GetTagItem(LlmTelemetryConventions.RequestModelTag), _model))
                    _spans.Enqueue(a);
            },
        };
        ActivitySource.AddActivityListener(_activities);

        _meters = new MeterListener
        {
            InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Name == LlmTelemetryConventions.MeterName)
                    listener.EnableMeasurementEvents(instrument);
            },
        };
        _meters.SetMeasurementEventCallback<double>((i, v, t, _) => Record(i, v, t));
        _meters.SetMeasurementEventCallback<long>((i, v, t, _) => Record(i, v, t));
        _meters.Start();
    }

    private void Record(Instrument instrument, double value, ReadOnlySpan<KeyValuePair<string, object?>> tags)
    {
        var dict = new Dictionary<string, object?>();
        foreach (var tag in tags)
            dict[tag.Key] = tag.Value;
        if (Equals(dict.GetValueOrDefault(LlmTelemetryConventions.RequestModelTag), _model))
            _measurements.Enqueue((instrument.Name, value, dict));
    }

    public void Dispose()
    {
        _activities.Dispose();
        _meters.Dispose();
    }

    private sealed class Scripted(params Func<HttpResponseMessage>[] responses) : HttpMessageHandler
    {
        private int _next;
        public int Calls => _next;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var i = Interlocked.Increment(ref _next) - 1;
            return Task.FromResult(responses[Math.Min(i, responses.Length - 1)]());
        }
    }

    private static Func<HttpResponseMessage> Respond(HttpStatusCode status, string body) =>
        () => new HttpResponseMessage(status) { Content = new StringContent(body) };

    private const string ClaudeOk = """
        {"model":"claude-answered","stop_reason":"end_turn","content":[{"type":"text","text":"the answer"}],
         "usage":{"input_tokens":12,"output_tokens":3}}
        """;

    private sealed class Claude : ClaudeProvider
    {
        public Claude(string model, HttpMessageHandler handler) : base("key", model, handler: handler) => RetryPolicy = FastRetry;
    }

    private sealed class OpenAi : OpenAiProvider
    {
        public OpenAi(string model, HttpMessageHandler handler) : base("key", model, handler: handler) => RetryPolicy = FastRetry;
    }

    private static void ShouldCarryNoText(Activity span)
    {
        foreach (var tag in span.TagObjects)
        {
            var text = tag.Value is string[] values ? string.Join(",", values) : tag.Value?.ToString() ?? "";
            text.Should().NotContain(Secret, $"tag {tag.Key} must not carry the prompt");
            text.Should().NotContain("the answer", $"tag {tag.Key} must not carry the response");
            text.Should().NotContain("sys-prompt", $"tag {tag.Key} must not carry the system prompt");
        }
    }

    [Fact]
    public async Task A_call_with_a_retry_is_one_span_with_the_GenAI_tags_and_its_metrics()
    {
        var handler = new Scripted(Respond(HttpStatusCode.ServiceUnavailable, "{}"), Respond(HttpStatusCode.OK, ClaudeOk));

        var response = await new Claude(_model, handler).SendMessageAsync(Prompt, new List<Tool>(), "sys-prompt");

        response.Failure.Should().BeNull();
        handler.Calls.Should().Be(2, "the first attempt was retried");
        var span = _spans.Should().ContainSingle("one span covers the retries").Subject;
        span.DisplayName.Should().Be($"chat {_model}");
        span.Kind.Should().Be(ActivityKind.Client);
        span.Status.Should().Be(ActivityStatusCode.Unset);
        span.GetTagItem(LlmTelemetryConventions.OperationNameTag).Should().Be("chat");
        span.GetTagItem(LlmTelemetryConventions.ProviderNameTag).Should().Be("Claude");
        span.GetTagItem(LlmTelemetryConventions.ResponseModelTag).Should().Be("claude-answered");
        span.GetTagItem(LlmTelemetryConventions.InputTokensTag).Should().Be(12);
        span.GetTagItem(LlmTelemetryConventions.OutputTokensTag).Should().Be(3);
        span.GetTagItem(LlmTelemetryConventions.FinishReasonsTag).Should().BeEquivalentTo(new[] { "end_turn" });
        span.GetTagItem(LlmTelemetryConventions.StreamingTag).Should().Be(false);
        span.GetTagItem(LlmTelemetryConventions.ErrorTypeTag).Should().BeNull();
        ShouldCarryNoText(span);

        _measurements.Where(m => m.Instrument == LlmTelemetryConventions.OperationDurationMetric).Should().ContainSingle()
            .Which.Value.Should().BeGreaterThan(0);
        _measurements.Where(m => m.Instrument == LlmTelemetryConventions.TokenUsageMetric)
            .Select(m => (m.Tags[LlmTelemetryConventions.TokenTypeTag], m.Value))
            .Should().BeEquivalentTo(new[] { ((object?)"input", 12d), ((object?)"output", 3d) });
        _measurements.Should().NotContain(m => m.Instrument == LlmTelemetryConventions.ErrorCountMetric);
    }

    [Fact]
    public async Task A_failed_call_is_an_Error_span_with_its_failure_kind_and_counts_as_an_error()
    {
        var handler = new Scripted(Respond(HttpStatusCode.Unauthorized, """{"error":{"message":"bad key"}}"""));

        var response = await new Claude(_model, handler).SendMessageAsync(Prompt, new List<Tool>(), "sys-prompt");

        response.Failure!.Kind.Should().Be(LlmFailureKind.Unauthorized);
        var span = _spans.Should().ContainSingle().Subject;
        span.Status.Should().Be(ActivityStatusCode.Error);
        span.GetTagItem(LlmTelemetryConventions.ErrorTypeTag).Should().Be("Unauthorized");
        ShouldCarryNoText(span);
        _measurements.Where(m => m.Instrument == LlmTelemetryConventions.ErrorCountMetric).Should().ContainSingle()
            .Which.Tags[LlmTelemetryConventions.ErrorTypeTag].Should().Be("Unauthorized");
        _measurements.Where(m => m.Instrument == LlmTelemetryConventions.OperationDurationMetric).Should().ContainSingle()
            .Which.Tags[LlmTelemetryConventions.ErrorTypeTag].Should().Be("Unauthorized");
    }

    [Fact]
    public async Task A_cancelled_call_ends_its_span_as_an_Error_and_still_throws()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = () => new Claude(_model, new Scripted(Respond(HttpStatusCode.OK, ClaudeOk)))
            .SendMessageAsync(Prompt, new List<Tool>(), "sys-prompt", cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        var span = _spans.Should().ContainSingle().Subject;
        span.Status.Should().Be(ActivityStatusCode.Error);
        span.GetTagItem(LlmTelemetryConventions.ErrorTypeTag).Should().BeOfType<string>()
            .Which.Should().EndWith("CanceledException");
    }

    private static string Sse(params string[] events) => string.Concat(events.Select(e => $"data: {e}\n\n")) + "data: [DONE]\n\n";

    [Fact]
    public async Task A_streamed_call_is_one_span_that_ends_with_the_stream_and_carries_its_usage()
    {
        var handler = new Scripted(Respond(HttpStatusCode.OK, Sse(
            """{"choices":[{"index":0,"delta":{"content":"the answer"}}],"usage":null}""",
            """{"choices":[{"index":0,"delta":{},"finish_reason":"stop"}],"usage":null}""",
            """{"model":"gpt-answered","choices":[],"usage":{"prompt_tokens":20,"completion_tokens":5,"total_tokens":25}}""")));

        await using var streaming = await new OpenAi(_model, handler).SendMessageStreamingAsync(Prompt, new List<Tool>(), "sys-prompt");
        streaming.Error.Should().BeNull();
        _spans.Should().BeEmpty("the call is not over until its stream is");

        await foreach (var _ in await streaming.GetStreamAsync()) { }

        var span = _spans.Should().ContainSingle().Subject;
        span.GetTagItem(LlmTelemetryConventions.ProviderNameTag).Should().Be("OpenAI");
        span.GetTagItem(LlmTelemetryConventions.StreamingTag).Should().Be(true);
        span.GetTagItem(LlmTelemetryConventions.InputTokensTag).Should().Be(20);
        span.GetTagItem(LlmTelemetryConventions.OutputTokensTag).Should().Be(5);
        span.Status.Should().Be(ActivityStatusCode.Unset);
        ShouldCarryNoText(span);
        _measurements.Where(m => m.Instrument == LlmTelemetryConventions.TokenUsageMetric).Should().HaveCount(2);
    }

    [Fact]
    public async Task A_stream_that_fails_to_connect_ends_its_span_at_once_as_an_Error()
    {
        var handler = new Scripted(Respond(HttpStatusCode.TooManyRequests, "{}"));

        await using var streaming = await new OpenAi(_model, handler).SendMessageStreamingAsync(Prompt, new List<Tool>(), "sys-prompt");

        streaming.Error.Should().NotBeNull();
        var span = _spans.Should().ContainSingle().Subject;
        span.Status.Should().Be(ActivityStatusCode.Error);
        span.GetTagItem(LlmTelemetryConventions.ErrorTypeTag).Should().Be("RateLimited");
        _measurements.Should().ContainSingle(m => m.Instrument == LlmTelemetryConventions.ErrorCountMetric);
    }

    [Fact]
    public async Task A_stream_disposed_unread_still_ends_its_span_once()
    {
        var handler = new Scripted(Respond(HttpStatusCode.OK, Sse("""{"choices":[{"index":0,"delta":{"content":"x"}}]}""")));

        var streaming = await new OpenAi(_model, handler).SendMessageStreamingAsync(Prompt, new List<Tool>(), "sys-prompt");
        await streaming.DisposeAsync();
        streaming.Dispose();

        _spans.Should().ContainSingle();
        _measurements.Where(m => m.Instrument == LlmTelemetryConventions.OperationDurationMetric).Should().ContainSingle();
    }

    [Fact]
    public async Task A_provider_whose_name_carries_the_model_reports_the_provider_alone()
    {
        var handler = new Scripted(Respond(HttpStatusCode.OK, """{"model":"m","message":{"role":"assistant","content":"ok"},"done":true}"""));

        await new OllamaProvider(_model, "http://localhost:11434", handler).SendMessageAsync(Prompt, new List<Tool>(), "sys-prompt");

        _spans.Should().ContainSingle().Which.GetTagItem(LlmTelemetryConventions.ProviderNameTag).Should().Be("Ollama");
    }
}
