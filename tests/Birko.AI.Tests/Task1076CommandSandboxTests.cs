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
    /// TASK-1076 (DraCode TASK-245): a command an agent runs inherited the host's environment and saw the whole machine.
    /// <see cref="RunCommandTool"/> now runs what an <see cref="ICommandSandbox"/> prepares, the agent hands its sandbox to
    /// its run tool (<see cref="Agent.CommandSandbox"/>, the user's decision: not on AgentOptions), and
    /// <see cref="BubblewrapSandbox"/> wraps a command in bubblewrap on Linux.
    /// </summary>
    public class Task1076CommandSandboxTests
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

        private sealed class TestAgent : Agent
        {
            public TestAgent() : base(new FakeProvider()) { }
            protected override string SystemPrompt => "test";
            public void Rebuild() => RebuildTools();
        }

        /// <summary>Records the request it saw and replaces it with one that prints a marker.</summary>
        private sealed class MarkerSandbox : ICommandSandbox
        {
            public ProcessRunRequest? Seen { get; private set; }

            public ProcessRunRequest Prepare(ProcessRunRequest request)
            {
                Seen = request;
                return OperatingSystem.IsWindows()
                    ? request with { FileName = Path.Combine(Environment.SystemDirectory, "cmd.exe"), RawArguments = "/c echo SANDBOXED" }
                    : request with { FileName = "/bin/sh", RawArguments = "-c \"echo SANDBOXED\"" };
            }
        }

        private static Dictionary<string, object> Command(string command, string arguments)
            => new() { ["command"] = command, ["arguments"] = arguments };

        [Fact]
        public async Task The_run_tool_runs_what_the_sandbox_prepared()
        {
            var sandbox = new MarkerSandbox();
            var tool = new RunCommandTool(sandbox);
            var workspace = Path.GetTempPath();

            var output = await tool.ExecuteAsync(workspace, Command("never-run-this-program", "--x"));

            output.Trim().Should().Be("SANDBOXED");
            sandbox.Seen!.FileName.Should().Be("never-run-this-program");
            sandbox.Seen.RawArguments.Should().Be("--x");
            sandbox.Seen.WorkingDirectory.Should().Be(workspace, "the sandbox decides per workspace from the request");
        }

        [Fact]
        public void The_agent_hands_its_sandbox_to_its_run_tool_after_construction_and_after_a_rebuild()
        {
            var agent = new TestAgent();
            var sandbox = new MarkerSandbox();

            agent.Tools.OfType<RunCommandTool>().Should().ContainSingle().Which.EffectiveSandbox.Should().BeNull("null is today's behaviour");

            agent.CommandSandbox = sandbox;
            agent.Tools.OfType<RunCommandTool>().Single().EffectiveSandbox.Should().BeSameAs(sandbox);

            agent.Rebuild();
            agent.Tools.OfType<RunCommandTool>().Single().EffectiveSandbox.Should().BeSameAs(sandbox, "a rebuilt tool list keeps it");

            agent.CommandSandbox = null;
            agent.Tools.OfType<RunCommandTool>().Single().EffectiveSandbox.Should().BeNull();
        }

        [Fact]
        public void Bubblewrap_wraps_an_argument_list_with_the_binds_namespaces_and_working_directory()
        {
            var sandbox = new BubblewrapSandbox(new BubblewrapOptions
            {
                WritablePaths = ["/work/project"],
                ReadOnlyPaths = ["/opt/granted"],
                SystemPaths = [],
            });
            var request = new ProcessRunRequest("dotnet", ["build", "-c", "Release"])
            {
                WorkingDirectory = "/work/project",
                InheritEnvironment = false,
                Environment = new Dictionary<string, string?> { ["HOME"] = "/work/home" },
            };

            var wrapped = sandbox.Prepare(request);

            wrapped.FileName.Should().Be("bwrap");
            wrapped.Arguments.Should().Equal(
                "--die-with-parent", "--new-session",
                "--tmpfs", "/tmp", "--dev", "/dev", "--proc", "/proc",
                "--ro-bind", "/opt/granted", "/opt/granted",
                "--bind", "/work/project", "/work/project",
                "--unshare-net",
                "--chdir", "/work/project",
                "--", "dotnet", "build", "-c", "Release");
            wrapped.InheritEnvironment.Should().BeFalse("the environment passes through as the request set it");
            wrapped.Environment.Should().BeSameAs(request.Environment);
            wrapped.WorkingDirectory.Should().Be("/work/project");
        }

        [Fact]
        public void Bubblewrap_with_network_allowed_does_not_unshare_it()
        {
            var wrapped = new BubblewrapSandbox(new BubblewrapOptions { SystemPaths = [], AllowNetwork = true })
                .Prepare(new ProcessRunRequest("true", []));

            wrapped.Arguments.Should().NotContain("--unshare-net");
        }

        [Fact]
        public void Bubblewrap_keeps_a_raw_argument_string_after_its_own_quoted_options()
        {
            var wrapped = new BubblewrapSandbox(new BubblewrapOptions { WritablePaths = ["/work/my project"], SystemPaths = [] })
                .Prepare(new ProcessRunRequest("sh", []) { RawArguments = "-c \"echo hi\"", WorkingDirectory = "/work/my project" });

            wrapped.FileName.Should().Be("bwrap");
            wrapped.Arguments.Should().BeEmpty();
            wrapped.RawArguments.Should().Contain("--bind \"/work/my project\" \"/work/my project\"")
                .And.EndWith("-- sh -c \"echo hi\"");
        }

        [Theory]
        [InlineData("plain", "plain")]
        [InlineData("with space", "\"with space\"")]
        [InlineData("a\"b", "\"a\\\"b\"")]
        [InlineData("ends\\", "\"ends\\\\\"")]
        [InlineData("", "\"\"")]
        public void Quoting_follows_the_runtime_splitting_rules(string argument, string quoted)
        {
            BubblewrapSandbox.Quote(argument).Should().Be(quoted);
        }

        [Fact]
        public void Bubblewrap_is_not_available_on_Windows()
        {
            if (!OperatingSystem.IsWindows()) return;
            BubblewrapSandbox.IsAvailable().Should().BeFalse();
        }
    }
}
