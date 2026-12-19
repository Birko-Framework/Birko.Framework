using System.Net;
using Birko.AI.Models;
using Birko.AI.Providers;
using FluentAssertions;
using Xunit;

namespace Birko.AI.Providers.Tests;

/// <summary>
/// TASK-1105 (from DraCode TASK-296; the user's decisions): a request longer than the model's context window was a plain
/// <see cref="LlmFailureKind.BadRequest"/>, so a consumer could not tell "too long, shorten it" from "broken". It is now
/// <see cref="LlmFailureKind.ContextWindowExceeded"/>: from a structured code first, then, on a 400 or 413 only, from each
/// provider's documented phrase (an exception to TASK-531's "never the text", the user's decision). Each reply below is
/// the provider's documented or observed shape.
/// </summary>
public class Task1105ContextWindowTests
{
    private sealed class Handler(int status, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            => Task.FromResult(new HttpResponseMessage((HttpStatusCode)status) { Content = new StringContent(body) });
    }

    private static readonly Birko.RetryPolicy NoRetry = new() { MaxRetries = 0 };

    private sealed class TestClaude : ClaudeProvider
    { public TestClaude(HttpMessageHandler h) : base("key", "model", handler: h) => RetryPolicy = NoRetry; }
    private sealed class TestOpenAi : OpenAiProvider
    { public TestOpenAi(HttpMessageHandler h) : base("key", handler: h) => RetryPolicy = NoRetry; }
    private sealed class TestGemini : GeminiProvider
    { public TestGemini(HttpMessageHandler h) : base("key", handler: h) => RetryPolicy = NoRetry; }
    private sealed class TestCompatible : OpenAiCompatibleProviderBase
    {
        public TestCompatible(HttpMessageHandler h) : base("model", "http://localhost:8000", "key", h) => RetryPolicy = NoRetry;
        protected override string ProviderName => "Compatible";
    }

    private static readonly Dictionary<string, Func<HttpMessageHandler, LlmProviderBase>> Providers = new()
    {
        ["Claude"] = h => new TestClaude(h),
        ["OpenAI"] = h => new TestOpenAi(h),
        ["Gemini"] = h => new TestGemini(h),
        ["Compatible"] = h => new TestCompatible(h),
    };

    private static readonly List<Message> Conversation = [new Message { Role = "user", Content = "hi" }];

    public static TheoryData<string, int, string> Rejections() => new()
    {
        // OpenAI and Azure OpenAI, Groq: the structured code.
        { "OpenAI", 400, """{"error":{"message":"This model's maximum context length is 128000 tokens. However, your messages resulted in 130000 tokens.","type":"invalid_request_error","param":"messages","code":"context_length_exceeded"}}""" },
        { "Compatible", 400, """{"error":{"message":"Please reduce the length of the messages or completion.","type":"invalid_request_error","param":"messages","code":"context_length_exceeded"}}""" },
        // Anthropic: only the message says it; and the 413 for the request's size.
        { "Claude", 400, """{"type":"error","error":{"type":"invalid_request_error","message":"prompt is too long: 210000 tokens > 200000 maximum"}}""" },
        // Anthropic: input plus max_tokens over the window (review).
        { "Claude", 400, """{"type":"error","error":{"type":"invalid_request_error","message":"input length and `max_tokens` exceed context limit: 190000 + 20000 > 200000, decrease input length or `max_tokens` and try again"}}""" },
        { "Claude", 413, """{"type":"error","error":{"type":"request_too_large","message":"Request exceeds the maximum allowed number of bytes."}}""" },
        // Gemini: the message.
        { "Gemini", 400, """{"error":{"code":400,"message":"The input token count (1200000) exceeds the maximum number of tokens allowed (1048576).","status":"INVALID_ARGUMENT"}}""" },
        // vLLM (top-level object), OpenRouter, DeepSeek, Mistral: "maximum context length" in the message.
        { "Compatible", 400, """{"object":"error","message":"This model's maximum context length is 32768 tokens. However, you requested 40000 tokens.","type":"BadRequestError","param":null,"code":400}""" },
        { "Compatible", 400, """{"error":{"message":"This endpoint's maximum context length is 131072 tokens. However, you requested about 150000 tokens.","code":400}}""" },
        // GitHub Copilot and Z.AI (Zhipu): their published shapes, not measured live (review).
        { "Compatible", 400, """{"error":{"message":"prompt token count of 141585 exceeds the limit of 128000","code":"model_max_prompt_tokens_exceeded"}}""" },
        { "Compatible", 400, """{"error":{"code":"1261","message":"Prompt exceeds max length"}}""" },
        // llama.cpp's server: the code, and the older message.
        { "Compatible", 400, """{"error":{"code":400,"message":"the request exceeds the available context size, try increasing it","type":"exceed_context_size_error","n_prompt_tokens":9000,"n_ctx":8192}}""" },
        { "Compatible", 400, """{"error":{"code":400,"message":"the request exceeds the available context size, try increasing it","type":"invalid_request_error"}}""" },
    };

    [Theory]
    [MemberData(nameof(Rejections))]
    public async Task A_context_window_rejection_has_its_own_kind(string provider, int status, string body)
    {
        var response = await Providers[provider](new Handler(status, body)).SendMessageAsync(Conversation, [], "system");

        response.StopReason.Should().Be("error");
        response.Failure.Should().NotBeNull();
        response.Failure!.Kind.Should().Be(LlmFailureKind.ContextWindowExceeded);
        response.Failure.StatusCode.Should().Be(status);
        response.Failure.IsTransient.Should().BeFalse("the same request fails the same way: it is never retried unchanged");
    }

    [Theory]
    [MemberData(nameof(Rejections))]
    public async Task A_streaming_context_window_rejection_has_its_own_kind(string provider, int status, string body)
    {
        await using var streaming = await Providers[provider](new Handler(status, body)).SendMessageStreamingAsync(Conversation, [], "system");

        streaming.FinalResponse!.Failure!.Kind.Should().Be(LlmFailureKind.ContextWindowExceeded);
    }

    [Theory]
    [InlineData(400, """{"error":{"message":"messages: roles must alternate","type":"invalid_request_error"}}""")]
    [InlineData(400, """{"error":{"message":"bad"}}""")]
    // A phrase on another status is not the context window: the text is read only for a 400 or 413.
    [InlineData(500, """{"error":{"message":"prompt is too long"}}""")]
    public async Task Other_failures_keep_their_kind(int status, string body)
    {
        var response = await new TestOpenAi(new Handler(status, body)).SendMessageAsync(Conversation, [], "system");

        response.Failure!.Kind.Should().NotBe(LlmFailureKind.ContextWindowExceeded);
    }

    [Fact]
    public async Task Claude_s_error_object_in_a_success_body_is_classified_by_its_message_too()
    {
        var body = """{"type":"error","error":{"type":"invalid_request_error","message":"prompt is too long: 210000 tokens > 200000 maximum"}}""";

        var response = await new TestClaude(new Handler(200, body)).SendMessageAsync(Conversation, [], "system");

        response.Failure!.Kind.Should().Be(LlmFailureKind.ContextWindowExceeded);
    }

    private sealed class TestZAi : ZAiProvider
    { public TestZAi(HttpMessageHandler h) : base("key", handler: h) => RetryPolicy = NoRetry; }

    // Ninth review: an OpenAI-style gateway or Z.AI may send the error in a 200 body.
    [Theory]
    [InlineData("Compatible", """{"error":{"message":"This model's maximum context length is 8192 tokens.","code":"context_length_exceeded"}}""")]
    [InlineData("ZAi", """{"error":{"code":"1261","message":"Prompt exceeds max length"}}""")]
    public async Task A_context_window_error_in_a_success_body_is_classified(string provider, string body)
    {
        LlmProviderBase p = provider == "ZAi" ? new TestZAi(new Handler(200, body)) : Providers[provider](new Handler(200, body));

        var response = await p.SendMessageAsync(Conversation, [], "system");

        response.Failure!.Kind.Should().Be(LlmFailureKind.ContextWindowExceeded);
    }

    [Fact]
    public void The_new_kind_has_the_next_pinned_value()
        => ((int)LlmFailureKind.ContextWindowExceeded).Should().Be(12, "a kind stored as an integer reads back as the same kind");
}
