using System.Net;
using Birko.AI.Models;
using Birko.AI.Providers;
using Birko.AI.Tools;
using FluentAssertions;
using Xunit;

namespace Birko.AI.Providers.Tests;

/// <summary>
/// TASK-1107 (from DraCode TASK-294): a tool call whose arguments were broken JSON failed the whole reply on the
/// OpenAI-style, OpenAI and Ollama parses (InvalidResponse, every other call lost), ran the tool with no arguments on Z.AI,
/// and reached the tool as one '_raw' argument on the streaming parses. Every path now returns the call marked
/// (<see cref="ContentBlock.InputError"/>, <see cref="ContentBlock.RawInput"/>, an empty Input) beside the reply's good
/// calls; the agent answers it (see Birko.AI.Tests).
/// </summary>
public class Task1107BrokenToolArgumentsTests
{
    private sealed class Canned(string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
    }

    private sealed class Compat(HttpMessageHandler handler) : OpenAiCompatibleProviderBase("m", "http://local", null, handler)
    {
        protected override string ProviderName => "Compatible";
    }

    private static readonly List<Message> Hi = [new() { Role = "user", Content = "hi" }];

    private static async Task<LlmResponse> Stream(ILlmProvider provider)
    {
        await using var streaming = await provider.SendMessageStreamingAsync(Hi, new List<Tool>(), "sys");
        await foreach (var _ in await streaming.GetStreamAsync()) { }
        return streaming.FinalResponse!;
    }

    private static string Sse(params string[] events) => string.Concat(events.Select(e => $"data: {e}\n\n")) + "data: [DONE]\n\n";

    // One good call and one broken one (a missing closing brace), in OpenAI's shape.
    private const string OpenAiReply = """
        {"choices":[{"message":{"role":"assistant","content":null,"tool_calls":[
          {"id":"c1","type":"function","function":{"name":"read_file","arguments":"{\"file_path\":\"a.txt\"}"}},
          {"id":"c2","type":"function","function":{"name":"write_file","arguments":"{\"file_path\":\"b.txt\",\"content\":\"x\""}}
        ]},"finish_reason":"tool_calls"}]}
        """;

    private static void OneGoodOneMarked(LlmResponse response)
    {
        response.StopReason.Should().Be("tool_use", "a reply whose only fault is a bad call is not an error");
        response.Failure.Should().BeNull();
        var calls = response.Content!.Where(b => b.Type == "tool_use").ToList();
        calls.Should().HaveCount(2);
        calls[0].InputError.Should().BeNull();
        calls[0].Input.Should().ContainKey("file_path");
        calls[1].Name.Should().Be("write_file");
        calls[1].InputError.Should().NotBeNullOrEmpty();
        calls[1].RawInput.Should().Contain("b.txt");
        calls[1].Input.Should().BeEmpty("no made-up or '_raw' argument reaches the tool");
    }

    [Fact]
    public async Task The_openai_style_parse_keeps_the_good_call_and_marks_the_broken_one()
        => OneGoodOneMarked(await new Compat(new Canned(OpenAiReply)).SendMessageAsync(Hi, new List<Tool>(), "sys"));

    [Fact]
    public async Task The_openai_parse_keeps_the_good_call_and_marks_the_broken_one()
        => OneGoodOneMarked(await new OpenAiProvider("key", handler: new Canned(OpenAiReply)).SendMessageAsync(Hi, new List<Tool>(), "sys"));

    [Fact]
    public async Task The_zai_parse_marks_the_broken_call_instead_of_running_it_empty()
        => OneGoodOneMarked(await new ZAiProvider("key", handler: new Canned(OpenAiReply)).SendMessageAsync(Hi, new List<Tool>(), "sys"));

    [Fact]
    public async Task The_openai_style_stream_marks_the_broken_call()
    {
        var body = Sse(
            """{"choices":[{"delta":{"tool_calls":[{"index":0,"id":"c1","function":{"name":"read_file","arguments":"{\"file_path\":\"a.txt\"}"}}]}}]}""",
            """{"choices":[{"delta":{"tool_calls":[{"index":1,"id":"c2","function":{"name":"write_file","arguments":"{\"file_path\":\"b.txt\",\"content\":\"x\""}}]}}]}""",
            """{"choices":[{"delta":{},"finish_reason":"tool_calls"}]}""");

        OneGoodOneMarked(await Stream(new Compat(new Canned(body))));
    }

    [Fact]
    public async Task The_ollama_parse_marks_a_broken_string_argument()
    {
        var body = """
            {"message":{"role":"assistant","content":"","tool_calls":[
              {"function":{"name":"read_file","arguments":{"file_path":"a.txt"}}},
              {"function":{"name":"write_file","arguments":"{\"file_path\":\"b.txt\",\"content\":\"x\""}}
            ]},"done":true}
            """;

        OneGoodOneMarked(await new OllamaProvider("m", "http://ollama", new Canned(body)).SendMessageAsync(Hi, new List<Tool>(), "sys"));
    }

    [Fact]
    public async Task The_claude_stream_marks_the_broken_call()
    {
        var body = Sse(
            """{"type":"message_start","message":{"usage":{"input_tokens":10}}}""",
            """{"type":"content_block_start","index":0,"content_block":{"type":"tool_use","id":"c1","name":"read_file","input":{}}}""",
            """{"type":"content_block_delta","index":0,"delta":{"type":"input_json_delta","partial_json":"{\"file_path\":\"a.txt\"}"}}""",
            """{"type":"content_block_stop","index":0}""",
            """{"type":"content_block_start","index":1,"content_block":{"type":"tool_use","id":"c2","name":"write_file","input":{}}}""",
            """{"type":"content_block_delta","index":1,"delta":{"type":"input_json_delta","partial_json":"{\"file_path\":\"b.txt\",\"content\":\"x\""}}""",
            """{"type":"content_block_stop","index":1}""",
            """{"type":"message_delta","delta":{"stop_reason":"tool_use"},"usage":{"output_tokens":20}}""",
            """{"type":"message_stop"}""");

        OneGoodOneMarked(await Stream(new ClaudeProvider("key", "claude", "http://claude", new Canned(body))));
    }

    [Fact]
    public void Json_that_is_not_an_object_is_unparsed_and_long_text_is_capped()
    {
        ContentBlock.ToolUse("i", "t", "[1,2]").InputError.Should().NotBeNull();
        ContentBlock.ToolUse("i", "t", "").InputError.Should().BeNull("no arguments is a valid call");
        var block = ContentBlock.ToolUse("i", "t", "{" + new string('x', 5_000));
        block.RawInput!.Length.Should().BeLessThanOrEqualTo(ContentBlock.RawInputMaxCharacters + 1);
    }

    // Review: arguments sent as an object were read as none (the tool ran empty), and a literal null ran it empty too.
    [Theory]
    [InlineData("Compatible")]
    [InlineData("OpenAI")]
    [InlineData("ZAi")]
    public async Task Arguments_sent_as_an_object_are_used_and_other_kinds_are_marked(string provider)
    {
        var body = """
            {"choices":[{"message":{"role":"assistant","content":null,"tool_calls":[
              {"id":"c1","type":"function","function":{"name":"read_file","arguments":{"file_path":"a.txt"}}},
              {"id":"c2","type":"function","function":{"name":"write_file","arguments":[1,2]}},
              {"id":"c3","type":"function","function":{"name":"write_file","arguments":"null"}}
            ]},"finish_reason":"tool_calls"}]}
            """;
        ILlmProvider p = provider switch
        {
            "OpenAI" => new OpenAiProvider("key", handler: new Canned(body)),
            "ZAi" => new ZAiProvider("key", handler: new Canned(body)),
            _ => new Compat(new Canned(body)),
        };

        var calls = (await p.SendMessageAsync(Hi, new List<Tool>(), "sys")).Content!.Where(b => b.Type == "tool_use").ToList();

        calls.Should().HaveCount(3);
        calls[0].InputError.Should().BeNull();
        calls[0].Input.Should().ContainKey("file_path");
        calls[1].InputError.Should().Contain("Array");
        calls[2].InputError.Should().Contain("null");
    }

    // Review: an escaped lone surrogate in the arguments threw past the parse and failed the reply.
    [Fact]
    public async Task A_lone_surrogate_in_the_arguments_marks_the_call()
    {
        var body = """
            {"choices":[{"message":{"role":"assistant","content":null,"tool_calls":[
              {"id":"c1","type":"function","function":{"name":"read_file","arguments":"{\"file_path\":\"\ud800\"}"}}
            ]},"finish_reason":"tool_calls"}]}
            """;

        var response = await new Compat(new Canned(body)).SendMessageAsync(Hi, new List<Tool>(), "sys");

        response.StopReason.Should().Be("tool_use");
        response.Content!.Single(b => b.Type == "tool_use").InputError.Should().NotBeNullOrEmpty();
    }

    // Third review: Ollama read the arguments its own way, so an array ran the tool empty and a lone surrogate failed the reply.
    [Fact]
    public async Task Ollama_marks_an_array_and_a_lone_surrogate()
    {
        var body = """
            {"message":{"role":"assistant","content":"","tool_calls":[
              {"function":{"name":"delete_file","arguments":["a.txt"]}},
              {"function":{"name":"read_file","arguments":"{\"p\":\"\ud800\"}"}}
            ]},"done":true}
            """;

        var response = await new OllamaProvider("m", "http://ollama", new Canned(body)).SendMessageAsync(Hi, new List<Tool>(), "sys");

        response.StopReason.Should().Be("tool_use");
        response.Content!.Where(b => b.Type == "tool_use").Should().HaveCount(2).And.OnlyContain(b => b.InputError != null);
    }

    [Fact]
    public async Task A_reply_that_cannot_be_read_at_all_is_still_invalid()
    {
        var response = await new Compat(new Canned("{not json")).SendMessageAsync(Hi, new List<Tool>(), "sys");

        response.Failure!.Kind.Should().Be(LlmFailureKind.InvalidResponse);
    }
}
