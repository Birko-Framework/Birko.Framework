using Birko.AI.Agents;
using Birko.AI.Models;
using Birko.AI.Providers;
using Birko.AI.Tools;
using Birko.Helpers;
using FluentAssertions;
using Xunit;

namespace Birko.AI.Tests
{
    /// <summary>
    /// TASK-1124 and TASK-1125: <see cref="Agent.CommandSandbox"/> promised to reach every <see cref="RunCommandTool"/>, and
    /// two paths broke it, each leaving commands to run unconfined while the agent reported a sandbox:
    /// - a run tool added with <see cref="Agent.AddTool"/> after the sandbox was set never got it (TASK-1124);
    /// - setting the agent's sandbox, or a rebuild, overwrote a tool's own sandbox with the agent's, which is null by
    ///   default, so a tool built with its own sandbox lost it (TASK-1125).
    /// The rule now: the agent's sandbox, while set, prepares every run tool's commands; a tool's own is never replaced.
    /// Each test runs a command, so it checks what runs, not only which field holds what.
    /// </summary>
    public class Task1124And1125SandboxReachTests
    {
        private sealed class FakeProvider : ILlmProvider
        {
            public string Name => "fake";
            public Action<string, string>? MessageCallback { get; set; }
            public Task<LlmResponse> SendMessageAsync(List<Message> messages, List<Tool> tools, string systemPrompt, CancellationToken cancellationToken = default)
                => Task.FromResult(new LlmResponse { Content = new() });
            public Task<LlmStreamingResponse> SendMessageStreamingAsync(List<Message> messages, List<Tool> tools, string systemPrompt, CancellationToken cancellationToken = default)
                => throw new NotSupportedException();
        }

        /// <summary>Replaces every request with one that prints its marker, so the output says which sandbox ran it.</summary>
        private sealed class MarkerSandbox(string marker) : ICommandSandbox
        {
            public ProcessRunRequest Prepare(ProcessRunRequest request)
                => OperatingSystem.IsWindows()
                    ? request with { FileName = Path.Combine(Environment.SystemDirectory, "cmd.exe"), RawArguments = $"/c echo {marker}" }
                    : request with { FileName = "/bin/sh", RawArguments = $"-c \"echo {marker}\"" };
        }

        /// <summary>An agent with no run tool of its own, so the only one is whatever a test adds.</summary>
        private sealed class NoRunToolAgent : Agent
        {
            public NoRunToolAgent() : base(new FakeProvider()) { }
            protected override string SystemPrompt => "test";
            protected override List<Tool> CreateTools() => base.CreateTools().Where(t => t is not RunCommandTool).ToList();
        }

        /// <summary>An agent whose run tool is built with its own sandbox, as a subclass's CreateTools may do.</summary>
        private sealed class OwnSandboxAgent : Agent
        {
            public static readonly MarkerSandbox Own = new("OWN");
            public OwnSandboxAgent() : base(new FakeProvider()) { }
            protected override string SystemPrompt => "test";
            protected override List<Tool> CreateTools()
                => base.CreateTools().Select(t => t is RunCommandTool ? new RunCommandTool(Own) : t).ToList();
            public void Rebuild() => RebuildTools();
        }

        private static Task<string> Run(Agent agent)
            => agent.Tools.OfType<RunCommandTool>().Single().ExecuteAsync(Path.GetTempPath(),
                new Dictionary<string, object> { ["command"] = "never-run-this-program", ["arguments"] = "--x" });

        [Fact]
        public async Task TASK_1124_a_run_tool_added_after_the_sandbox_was_set_runs_in_it()
        {
            var agent = new NoRunToolAgent();
            agent.CommandSandbox = new MarkerSandbox("AGENT");

            agent.AddTool(new RunCommandTool());

            (await Run(agent)).Trim().Should().Be("AGENT", "the agent's sandbox reaches a tool added later");
        }

        [Fact]
        public async Task TASK_1124_a_run_tool_added_before_the_sandbox_was_set_runs_in_it_too()
        {
            var agent = new NoRunToolAgent();
            agent.AddTool(new RunCommandTool());

            agent.CommandSandbox = new MarkerSandbox("AGENT");

            (await Run(agent)).Trim().Should().Be("AGENT");
        }

        [Fact]
        public async Task TASK_1125_a_tools_own_sandbox_survives_a_rebuild_and_an_agent_with_none()
        {
            var agent = new OwnSandboxAgent();
            (await Run(agent)).Trim().Should().Be("OWN", "built with its own sandbox, the agent having none");

            agent.Rebuild();
            (await Run(agent)).Trim().Should().Be("OWN", "a rebuild with no agent sandbox used to erase it");

            agent.CommandSandbox = null;
            (await Run(agent)).Trim().Should().Be("OWN", "setting the agent's sandbox to none used to erase it");
        }

        [Fact]
        public async Task TASK_1125_the_agents_sandbox_wins_while_set_and_the_tools_own_comes_back_after()
        {
            var agent = new OwnSandboxAgent();

            agent.CommandSandbox = new MarkerSandbox("AGENT");
            (await Run(agent)).Trim().Should().Be("AGENT", "the host's policy applies to every run tool while it is set");

            agent.Rebuild();
            (await Run(agent)).Trim().Should().Be("AGENT", "and to the rebuilt ones");

            agent.CommandSandbox = null;
            (await Run(agent)).Trim().Should().Be("OWN", "the tool's own was kept underneath, not overwritten");
        }
    }
}
