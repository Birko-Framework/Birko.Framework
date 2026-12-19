using System.Text.Json;
using Birko.AI.Agents;
using Birko.AI.Models;
using Birko.AI.Providers;
using Birko.AI.Tools;
using FluentAssertions;
using Xunit;

namespace Birko.AI.Tests
{
    /// <summary>
    /// TASK-1107 (from DraCode TASK-294): a call whose arguments did not parse ended the run (the reply failed) or ran the
    /// tool with no arguments. The agent now answers it with an error naming the parser's error and asking for the call
    /// again, runs the reply's other calls, and goes on.
    /// </summary>
    public class Task1107UnparsedToolCallTests
    {
        private sealed class EchoTool : Tool
        {
            public int Runs;
            public override string Name => "echo";
            public override string Description => "echo";
            public override object? InputSchema => new { type = "object" };
            public override Task<string> ExecuteAsync(string workingDirectory, Dictionary<string, object> input, CancellationToken cancellationToken = default)
            {
                Runs++;
                return Task.FromResult("echoed " + input["text"]);
            }
        }

        private sealed class Scripted : ILlmProvider
        {
            public List<List<Message>> Sent { get; } = new();
            public string Name => "scripted";
            public Action<string, string>? MessageCallback { get; set; }

            public Task<LlmResponse> SendMessageAsync(List<Message> messages, List<Tool> tools, string systemPrompt, CancellationToken cancellationToken = default)
            {
                Sent.Add(messages.ToList());
                if (Sent.Count > 1)
                    return Task.FromResult(new LlmResponse { StopReason = "end_turn", Content = new() { new() { Type = "text", Text = "done" } } });
                return Task.FromResult(new LlmResponse
                {
                    StopReason = "tool_use",
                    Content = new()
                    {
                        ContentBlock.ToolUse("good", "echo", """{"text":"hi"}"""),
                        ContentBlock.ToolUse("bad", "echo", """{"text":"hi" """),
                    },
                });
            }

            public Task<LlmStreamingResponse> SendMessageStreamingAsync(List<Message> messages, List<Tool> tools, string systemPrompt, CancellationToken cancellationToken = default)
                => throw new NotSupportedException();
        }

        private sealed class TestAgent(ILlmProvider provider, EchoTool tool) : Agent(provider, new AgentOptions { Interactive = false })
        {
            protected override string SystemPrompt => "test";
            protected override List<Tool> CreateTools() => [tool];
        }

        private sealed class Recording : AgentHooks
        {
            public List<ToolCallStarted> Started { get; } = new();
            public List<ToolCallFinished> Finished { get; } = new();
            public override ValueTask OnToolCallStartingAsync(ToolCallStarted call, CancellationToken cancellationToken) { Started.Add(call); return default; }
            public override ValueTask OnToolCallFinishedAsync(ToolCallFinished call, CancellationToken cancellationToken) { Finished.Add(call); return default; }
        }

        // Review: an unknown tool with broken arguments was told to resend its arguments.
        [Fact]
        public async Task An_unknown_tool_is_said_before_its_broken_arguments()
        {
            var provider = new UnknownToolScript();
            await new TestAgent(provider, new EchoTool()).RunWithOutcomeAsync("go", maxIterations: 3);

            var answer = JsonSerializer.SerializeToElement(provider.Sent[1].Last().Content).EnumerateArray().Single();
            answer.GetProperty("content").GetString().Should().StartWith("Error: Unknown tool 'raed_file'");
        }

        private sealed class UnknownToolScript : ILlmProvider
        {
            public List<List<Message>> Sent { get; } = new();
            public string Name => "scripted";
            public Action<string, string>? MessageCallback { get; set; }
            public Task<LlmResponse> SendMessageAsync(List<Message> messages, List<Tool> tools, string systemPrompt, CancellationToken cancellationToken = default)
            {
                Sent.Add(messages.ToList());
                return Task.FromResult(Sent.Count > 1
                    ? new LlmResponse { StopReason = "end_turn", Content = new() { new() { Type = "text", Text = "done" } } }
                    : new LlmResponse { StopReason = "tool_use", Content = new() { ContentBlock.ToolUse("x", "raed_file", "{\"a\":") } });
            }
            public Task<LlmStreamingResponse> SendMessageStreamingAsync(List<Message> messages, List<Tool> tools, string systemPrompt, CancellationToken cancellationToken = default)
                => throw new NotSupportedException();
        }

        // Review: hooks were told an unparsed call started and finished like a real run.
        [Fact]
        public async Task Hooks_can_tell_a_refused_call_from_a_run()
        {
            var hooks = new Recording();
            var agent = new TestAgent(new Scripted(), new EchoTool()) { Hooks = hooks };

            await agent.RunWithOutcomeAsync("go", maxIterations: 5);

            hooks.Started.Single(c => c.ToolUseId == "bad").InputError.Should().NotBeNullOrEmpty();
            hooks.Finished.Single(c => c.ToolUseId == "bad").InputError.Should().NotBeNullOrEmpty();
            hooks.Finished.Single(c => c.ToolUseId == "good").InputError.Should().BeNull();
        }

        [Fact]
        public async Task The_run_survives_and_the_next_turn_answers_both_calls()
        {
            var tool = new EchoTool();
            var provider = new Scripted();

            var result = await new TestAgent(provider, tool).RunWithOutcomeAsync("go", maxIterations: 5);

            result.Outcome.Should().Be(AgentRunOutcome.Completed, "a broken call does not end the run");
            tool.Runs.Should().Be(1, "the broken call is never run");
            var answers = JsonSerializer.SerializeToElement(provider.Sent[1].Last().Content).EnumerateArray()
                .ToDictionary(e => e.GetProperty("tool_use_id").GetString()!, e => e.GetProperty("content").GetString()!);
            answers["good"].Should().Be("echoed hi");
            answers["bad"].Should().StartWith("Error: the arguments of this echo call are not valid JSON")
                .And.Contain("Send the call again").And.Contain("\"text\":\"hi\"");
        }
    }
}
