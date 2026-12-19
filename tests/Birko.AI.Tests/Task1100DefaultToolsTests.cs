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
    /// TASK-1100 (the user's decisions; asked for after DraCode's TASK-300): the default tools for an agent that runs without
    /// a person. Measured before the fix: ask_user answered an error on every headless call and display_text "displayed" to
    /// a logging callback; write_file wrote an empty file for a missing content and answered an existing file with a
    /// "Warning:" the agent took for success; read_file, run_command, search_code and list_files returned their whole
    /// output, and the walk went into .git, node_modules, bin and obj.
    /// </summary>
    public class Task1100DefaultToolsTests : IDisposable
    {
        private readonly string _workspace = Path.Combine(Path.GetTempPath(), "birko-task1100-" + Guid.NewGuid().ToString("N"));

        public Task1100DefaultToolsTests() => Directory.CreateDirectory(_workspace);

        public void Dispose()
        {
            try { Directory.Delete(_workspace, recursive: true); } catch (IOException) { }
        }

        private sealed class ScriptedProvider(params LlmResponse[] replies) : ILlmProvider
        {
            private int _next;
            public List<List<Tool>> ToolsSeen { get; } = new();
            public List<string> Conversations { get; } = new();
            public string Name => "scripted";
            public Action<string, string>? MessageCallback { get; set; }

            public Task<LlmResponse> SendMessageAsync(List<Message> messages, List<Tool> tools, string systemPrompt, CancellationToken cancellationToken = default)
            {
                ToolsSeen.Add(tools.ToList());
                Conversations.Add(JsonSerializer.Serialize(messages));
                return Task.FromResult(_next < replies.Length ? replies[_next++] : new LlmResponse { StopReason = "end_turn", Content = new() });
            }

            public Task<LlmStreamingResponse> SendMessageStreamingAsync(List<Message> messages, List<Tool> tools, string systemPrompt, CancellationToken cancellationToken = default)
                => throw new NotSupportedException();
        }

        private sealed class TestAgent(ILlmProvider provider, AgentOptions options) : Agent(provider, options)
        {
            protected override string SystemPrompt => "test";
        }

        private static IEnumerable<string> Names(IEnumerable<Tool> tools) => tools.Select(t => t.Name);

        // ── who is offered ask_user and display_text ──

        [Fact]
        public void A_headless_agent_is_not_offered_the_person_tools()
        {
            var agent = new TestAgent(new ScriptedProvider(), new AgentOptions());
            agent.SetMessageCallback((_, _) => { });   // a logging callback is no person

            Names(agent.OfferedTools).Should().NotContain(new[] { "ask_user", "display_text" });
            Names(agent.OfferedTools).Should().Contain(new[] { "read_file", "write_file", "run_command" });
            Names(agent.Tools).Should().Contain("ask_user", "the tools stay; only the offer changes");
        }

        [Fact]
        public void A_prompt_callback_set_after_construction_offers_both()
        {
            var agent = new TestAgent(new ScriptedProvider(), new AgentOptions { Interactive = true });
            agent.SetMessageCallback((_, _) => { });
            agent.Tools.OfType<AskUserTool>().Single().PromptCallback = (_, _) => Task.FromResult("yes");

            Names(agent.OfferedTools).Should().Contain(new[] { "ask_user", "display_text" });
        }

        [Fact]
        public void A_non_interactive_agent_with_an_auto_answer_keeps_ask_user_only()
        {
            var agent = new TestAgent(new ScriptedProvider(), new AgentOptions { Interactive = false, DefaultPromptResponse = "proceed" });
            agent.SetMessageCallback((_, _) => { });

            Names(agent.OfferedTools).Should().Contain("ask_user").And.NotContain("display_text");
            Names(new TestAgent(new ScriptedProvider(), new AgentOptions { Interactive = false }).OfferedTools)
                .Should().NotContain(new[] { "ask_user", "display_text" });
        }

        [Fact]
        public async Task The_provider_is_given_the_offered_tools()
        {
            var provider = new ScriptedProvider();
            var agent = new TestAgent(provider, new AgentOptions());

            await agent.RunAsync("hi", 1);

            Names(provider.ToolsSeen.Single()).Should().NotContain("ask_user");
        }

        // ── write_file ──

        private Dictionary<string, object> Write(string path, string? content, bool? checkExists = null)
        {
            var input = new Dictionary<string, object> { ["file_path"] = path };
            if (content != null) input["content"] = content;
            if (checkExists != null) input["check_exists"] = checkExists.Value.ToString();
            return input;
        }

        [Fact]
        public async Task Write_file_without_content_is_an_error_and_writes_nothing()
        {
            var tool = new WriteFileTool { Options = new AgentOptions() };

            var result = await tool.ExecuteAsync(_workspace, Write("a.txt", null));

            result.Should().StartWith("Error:").And.Contain("content");
            File.Exists(Path.Combine(_workspace, "a.txt")).Should().BeFalse();
            (await tool.ExecuteAsync(_workspace, Write("empty.txt", ""))).Should().Be("OK", "an empty string is a deliberate empty file");
        }

        [Fact]
        public async Task Write_file_over_an_existing_file_is_an_error_the_agent_sees_as_one()
        {
            var tool = new WriteFileTool { Options = new AgentOptions() };
            await File.WriteAllTextAsync(Path.Combine(_workspace, "a.txt"), "kept");

            var result = await tool.ExecuteAsync(_workspace, Write("a.txt", "new"));

            result.Should().StartWith("Error:", "the agent reads only \"Error:\" as an error");
            (await File.ReadAllTextAsync(Path.Combine(_workspace, "a.txt"))).Should().Be("kept");
            (await tool.ExecuteAsync(_workspace, Write("a.txt", "new", checkExists: false))).Should().Be("OK");
        }

        // ── read_file pages ──

        [Fact]
        public async Task Read_file_over_the_cap_is_read_in_pages_to_the_end()
        {
            var lines = Enumerable.Range(1, 400).Select(i => $"line {i:D4} " + new string('x', 40)).ToArray();
            await File.WriteAllLinesAsync(Path.Combine(_workspace, "big.txt"), lines);
            var tool = new ReadFileTool { Options = new AgentOptions { MaxToolResultCharacters = 5_000 } };

            var seen = new List<string>();
            int? offset = null;
            for (var page = 0; page < 20; page++)
            {
                var input = new Dictionary<string, object> { ["file_path"] = "big.txt" };
                if (offset != null) input["offset"] = offset.Value;
                var result = await tool.ExecuteAsync(_workspace, input);
                result.Length.Should().BeLessThanOrEqualTo(5_000, "a page, its note included, is within the cap");
                seen.AddRange(result.Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.StartsWith("line ")));
                var next = System.Text.RegularExpressions.Regex.Match(result, @"offset=(\d+)");
                if (!next.Success) break;
                offset = int.Parse(next.Groups[1].Value);
            }

            seen.Should().Equal(lines, "every line, once, in order");
        }

        [Fact]
        public async Task Read_file_reads_a_line_range_and_refuses_one_past_the_end()
        {
            await File.WriteAllTextAsync(Path.Combine(_workspace, "s.txt"), "a\nb\nc\nd\n");
            var tool = new ReadFileTool { Options = new AgentOptions() };

            var page = await tool.ExecuteAsync(_workspace, new() { ["file_path"] = "s.txt", ["offset"] = 2, ["limit"] = 2 });

            page.Should().StartWith("b\nc\n").And.Contain("Lines 2-3 of 4").And.Contain("offset=4");
            (await tool.ExecuteAsync(_workspace, new() { ["file_path"] = "s.txt", ["offset"] = 9 })).Should().StartWith("Error:");
            (await tool.ExecuteAsync(_workspace, new() { ["file_path"] = "s.txt" })).Should().Be("a\nb\nc\nd\n",
                "a small file is returned whole, as before");
        }

        // ── the skip list ──

        private void Tree()
        {
            Directory.CreateDirectory(Path.Combine(_workspace, "src"));
            Directory.CreateDirectory(Path.Combine(_workspace, "node_modules", "pkg"));
            Directory.CreateDirectory(Path.Combine(_workspace, ".git"));
            File.WriteAllText(Path.Combine(_workspace, "src", "a.cs"), "needle");
            File.WriteAllText(Path.Combine(_workspace, "node_modules", "pkg", "index.js"), "needle");
            File.WriteAllText(Path.Combine(_workspace, ".git", "HEAD"), "needle");
        }

        [Fact]
        public async Task List_files_skips_the_ignored_directories_unless_asked()
        {
            Tree();
            var tool = new ListFilesTool { Options = new AgentOptions() };

            var listed = await tool.ExecuteAsync(_workspace, new() { ["recursive"] = "true" });
            listed.Should().Contain("a.cs").And.NotContain("index.js").And.NotContain("HEAD").And.Contain("Not walked: .git, node_modules");

            (await tool.ExecuteAsync(_workspace, new() { ["recursive"] = "true", ["include_ignored"] = "true" })).Should().Contain("index.js")
                .And.Contain("HEAD", "include_ignored walks .git too, though it is hidden on Linux (TASK-1101's merge gate)");
            (await tool.ExecuteAsync(_workspace, new() { ["directory"] = "node_modules", ["recursive"] = "true" })).Should().Contain("index.js",
                "a directory listed directly is walked");
        }

        [Fact]
        public async Task Search_code_skips_the_ignored_directories_and_the_list_is_configurable()
        {
            Tree();
            var tool = new SearchCodeTool { Options = new AgentOptions() };

            var found = await tool.ExecuteAsync(_workspace, new() { ["query"] = "needle" });
            found.Should().Contain("a.cs").And.NotContain("index.js").And.Contain("Not searched");

            var custom = new SearchCodeTool { Options = new AgentOptions { IgnoredDirectories = new() { "src" } } };
            var withCustom = await custom.ExecuteAsync(_workspace, new() { ["query"] = "needle" });
            withCustom.Should().Contain("index.js").And.NotContain("a.cs");
        }

        // ── caps ──

        [Fact]
        public void A_command_output_keeps_its_start_and_its_end()
        {
            var output = "START" + new string('x', 100_000) + "THE-ERROR-AT-THE-END";

            var cut = ToolOutput.CapHeadAndTail(output, 30_000);

            cut.Should().StartWith("START").And.EndWith("THE-ERROR-AT-THE-END").And.Contain("omitted from the middle");
            cut.Length.Should().BeLessThanOrEqualTo(30_000);
            ToolOutput.CapHeadAndTail("short", 30_000).Should().Be("short");
            ToolOutput.Cap(output, 0).Should().Be(output, "0 is unlimited");
        }

        private sealed class BigTool : Tool
        {
            public override string Name => "big";
            public override string Description => "returns a lot";
            public override object? InputSchema => new { type = "object", properties = new { } };
            public override Task<string> ExecuteAsync(string workingDirectory, Dictionary<string, object> input, CancellationToken cancellationToken = default)
                => Task.FromResult(new string('y', 200_000));
        }

        [Fact]
        public async Task The_agent_caps_any_tool_result_a_custom_tool_included()
        {
            var provider = new ScriptedProvider(
                new LlmResponse
                {
                    StopReason = "tool_use",
                    Content = new() { new ContentBlock { Type = "tool_use", Id = "t1", Name = "big", Input = new() } }
                },
                new LlmResponse { StopReason = "end_turn", Content = new() { new ContentBlock { Type = "text", Text = "done" } } });
            var agent = new TestAgent(provider, new AgentOptions());
            agent.AddTool(new BigTool());

            await agent.RunAsync("go", 3);

            var sent = provider.Conversations.Last();
            sent.Should().MatchRegex(@"Result cut: showing \d{2},\d{3} of 200,000 characters");
            sent.Length.Should().BeLessThan(40_000);
        }

        // ── TASK-1100's merge gate ──

        [Fact]
        public async Task Through_the_agent_read_file_keeps_its_next_page_offset()
        {
            var lines = Enumerable.Range(1, 3000).Select(i => $"line {i:D4} " + new string('x', 60)).ToArray();
            await File.WriteAllLinesAsync(Path.Combine(_workspace, "big.txt"), lines);
            var provider = new ScriptedProvider(new LlmResponse
            {
                StopReason = "tool_use",
                Content = new() { new ContentBlock { Type = "tool_use", Id = "r1", Name = "read_file", Input = new() { ["file_path"] = "big.txt" } } }
            });
            var agent = new TestAgent(provider, new AgentOptions { WorkingDirectory = _workspace });

            await agent.RunAsync("read", 2);

            provider.Conversations.Last().Should().MatchRegex(@"Read on with offset=\d+\.").And.NotContain("Result cut:",
                "the tool's own page fits the cap, so the agent's safety net does not cut its note");
        }

        [Fact]
        public async Task One_line_longer_than_a_page_is_read_by_characters_to_its_end()
        {
            var huge = new string('m', 12_000) + "END";
            await File.WriteAllTextAsync(Path.Combine(_workspace, "min.js"), huge + "\nsecond");
            var tool = new ReadFileTool { Options = new AgentOptions { MaxToolResultCharacters = 5_000 } };

            var text = new System.Text.StringBuilder();
            var input = new Dictionary<string, object> { ["file_path"] = "min.js" };
            for (var guard = 0; guard < 10; guard++)
            {
                var page = await tool.ExecuteAsync(_workspace, input);
                page.Length.Should().BeLessThanOrEqualTo(5_000);
                var noteAt = page.LastIndexOf("\n\n[Line ", StringComparison.Ordinal);
                text.Append(noteAt >= 0 ? page[..noteAt] : page);
                var more = System.Text.RegularExpressions.Regex.Match(page, @"offset=(\d+) and from_char=(\d+)");
                if (!more.Success) { page.Should().Contain("offset=2"); break; }
                input = new() { ["file_path"] = "min.js", ["offset"] = more.Groups[1].Value, ["from_char"] = more.Groups[2].Value };
            }

            text.ToString().Should().Be(huge);
        }

        [Fact]
        public async Task No_match_and_no_files_still_say_what_was_not_searched()
        {
            Directory.CreateDirectory(Path.Combine(_workspace, "node_modules", "pkg"));
            File.WriteAllText(Path.Combine(_workspace, "node_modules", "pkg", "index.js"), "needle");

            (await new SearchCodeTool { Options = new AgentOptions() }.ExecuteAsync(_workspace, new() { ["query"] = "needle" }))
                .Should().StartWith("No matches").And.Contain("Not searched: node_modules");
            (await new ListFilesTool { Options = new AgentOptions() }.ExecuteAsync(_workspace, new() { ["recursive"] = "true" }))
                .Should().StartWith("No files found").And.Contain("Not walked: node_modules");
        }

        [Fact]
        public async Task A_tool_the_conversation_already_called_stays_offered()
        {
            var provider = new ScriptedProvider(new LlmResponse
            {
                StopReason = "tool_use",
                Content = new() { new ContentBlock { Type = "tool_use", Id = "d1", Name = "display_text", Input = new() { ["text"] = "hi" } } }
            });
            var agent = new TestAgent(provider, new AgentOptions());   // headless: display_text is not offered

            await agent.RunAsync("go", 2);

            Names(provider.ToolsSeen[0]).Should().NotContain("display_text");
            Names(provider.ToolsSeen[1]).Should().Contain("display_text", "its tool_use is in the history the request carries");
        }

        [Fact]
        public async Task A_page_of_a_crlf_file_keeps_its_line_endings()
        {
            await File.WriteAllTextAsync(Path.Combine(_workspace, "w.txt"), "a\r\nb\r\nc\r\nd\r\n");
            var tool = new ReadFileTool { Options = new AgentOptions() };

            (await tool.ExecuteAsync(_workspace, new() { ["file_path"] = "w.txt", ["offset"] = 2, ["limit"] = 2 }))
                .Should().StartWith("b\r\nc\r\n");
        }

        [Fact]
        public void A_tool_used_in_a_restored_conversation_stays_offered()
        {
            var agent = new TestAgent(new ScriptedProvider(), new AgentOptions { Interactive = false });
            var restored = JsonSerializer.Deserialize<JsonElement>(
                """[{"type":"tool_use","id":"a1","name":"ask_user","input":{"question":"?"}}]""");
            var conversation = new List<Message> { new() { Role = "user", Content = "go" }, new() { Role = "assistant", Content = restored } };

            var offered = typeof(Agent).GetMethod("ToolsForCall", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                .Invoke(agent, new object?[] { conversation }) as List<Tool>;

            Names(offered!).Should().Contain("ask_user");
        }
    }
}
