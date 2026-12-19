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
    /// TASK-1105 (from DraCode TASK-296; the user's decisions): an agent sent its whole conversation on every call, so a long
    /// run of 30,000-character tool results overflowed the model's context. <see cref="AgentOptions.MaxConversationCharacters"/>
    /// (0 = off, the default, as Symbio and DraCode asked) makes it send a copy within the budget: the first user message
    /// with a note, a tail starting at an assistant turn, cut to three quarters at a time so the copy's start holds across
    /// calls (prompt caching), and the text of any left-out plain-text user turn carried in the note (DraCode: a person's
    /// answers arrive mid-run). The run's conversation keeps everything.
    /// </summary>
    public class Task1105ConversationBudgetTests
    {
        private static Message User(string text) => new() { Role = "user", Content = text };

        private static Message ToolCall(string id) => new()
        {
            Role = "assistant",
            Content = new List<ContentBlock> { new() { Type = "tool_use", Id = id, Name = "read_file", Input = new() { ["file_path"] = "a" } } },
        };

        private static Message ToolResult(string id, int size) => new()
        {
            Role = "user",
            Content = new List<object> { new { type = "tool_result", tool_use_id = id, content = new string('x', size) } },
        };

        // first user message, then n tool turns of `size` characters each
        private static List<Message> Run(int turns, int size)
        {
            var conversation = new List<Message> { User("the task") };
            for (var i = 0; i < turns; i++)
            {
                conversation.Add(ToolCall("t" + i));
                conversation.Add(ToolResult("t" + i, size));
            }
            return conversation;
        }

        // Measured as the window measures (characters as written): the default encoder writes '"' and '<' as six characters.
        private static int Size(IEnumerable<Message> messages) => messages.Sum(ConversationCheckpoint.MeasuredLength);

        private static IEnumerable<string?> ToolUseIds(IEnumerable<Message> messages)
            => messages.SelectMany(m => m.Content as IEnumerable<ContentBlock> ?? []).Where(b => b.Type == "tool_use").Select(b => b.Id);

        private static IEnumerable<string?> ToolResultIds(IEnumerable<Message> messages)
            => messages.Where(m => m.Content is List<object>).SelectMany(m => JsonSerializer.SerializeToElement(m.Content).EnumerateArray())
                .Select(e => e.GetProperty("tool_use_id").GetString());

        // ── the window ──

        [Fact]
        public void Off_or_within_budget_sends_the_conversation_itself()
        {
            var conversation = Run(3, 100);

            new ConversationWindow(0).Prepare(conversation).Should().BeSameAs(conversation);
            new ConversationWindow(1_000_000).Prepare(conversation).Should().BeSameAs(conversation);
        }

        [Fact]
        public void Over_budget_keeps_the_first_message_and_whole_tool_pairs_within_three_quarters()
        {
            var conversation = Run(20, 1_000);
            var window = new ConversationWindow(8_000);

            var sent = window.Prepare(conversation);

            sent[0].Should().BeSameAs(conversation[0]);
            sent[1].GetText().Should().Contain("left out");
            sent[2].Role.Should().Be("assistant", "the tail starts at an assistant turn");
            ToolResultIds(sent).Should().BeSubsetOf(ToolUseIds(sent), "a tool result is never sent without its call");
            Size(sent).Should().BeLessThanOrEqualTo(8_000 * 3 / 4 + 200);
            window.LeftOut.Should().BeGreaterThan(0);
            conversation.Should().HaveCount(41, "the conversation itself is never changed");
            conversation[0].GetText().Should().Be("the task");
        }

        [Fact]
        public void The_cut_holds_across_calls_until_the_budget_is_reached_again()
        {
            var conversation = Run(20, 1_000);
            var window = new ConversationWindow(8_000);
            var firstTail = window.Prepare(conversation)[2];

            conversation.Add(ToolCall("n1"));
            conversation.Add(ToolResult("n1", 500));
            window.Prepare(conversation)[2].Should().BeSameAs(firstTail, "the copy's start does not move while it fits (prompt caching)");

            for (var i = 0; i < 10; i++)
            {
                conversation.Add(ToolCall("m" + i));
                conversation.Add(ToolResult("m" + i, 1_000));
            }
            var later = window.Prepare(conversation);
            later[2].Should().NotBeSameAs(firstTail, "over the budget again, it cuts again");
            Size(later).Should().BeLessThanOrEqualTo(8_000);
        }

        [Fact]
        public void A_left_out_user_text_turn_is_carried_in_the_note()
        {
            var conversation = Run(5, 2_000);
            conversation.Add(new Message { Role = "assistant", Content = new List<ContentBlock> { new() { Type = "text", Text = "Which database?" } } });
            conversation.Add(User("[Human answer] Use PostgreSQL."));
            conversation.AddRange(Run(10, 2_000).Skip(1));

            var sent = new ConversationWindow(12_000).Prepare(conversation);

            sent.Skip(2).Select(m => m.GetText()).Should().NotContain(t => t.Contains("Use PostgreSQL"), "the turn itself was left out");
            sent[1].GetText().Should().Contain("[Human answer] Use PostgreSQL.", "a person's answer is never lost to the trim");
        }

        // Review: a conversation restored as JSON elements (DraCode's shape) lost its user turns and got no note.
        [Fact]
        public void A_conversation_restored_as_json_elements_is_noted_and_keeps_its_user_turns()
        {
            var live = Run(5, 2_000);
            live.Add(new Message { Role = "assistant", Content = new List<ContentBlock> { new() { Type = "text", Text = "?" } } });
            live.Add(User("the specification changed"));
            live.AddRange(Run(10, 2_000).Skip(1));
            var restored = JsonSerializer.Deserialize<List<Message>>(JsonSerializer.Serialize(live))!;
            restored[0].Content.Should().BeOfType<JsonElement>("this is the shape a plain JSON round trip leaves");

            var sent = new ConversationWindow(12_000).Prepare(restored);

            sent[1].GetText().Should().Contain("left out").And.Contain("the specification changed");
        }

        // Review: the carried text was never capped, so many mid-run notes outgrew the budget and every call cut again.
        [Fact]
        public void Carried_user_text_is_capped_and_the_cut_still_holds()
        {
            var conversation = new List<Message> { User("the task") };
            for (var i = 0; i < 30; i++)
            {
                conversation.Add(ToolCall("t" + i));
                conversation.Add(ToolResult("t" + i, 500));
                conversation.Add(new Message { Role = "assistant", Content = new List<ContentBlock> { new() { Type = "text", Text = "ok" } } });
                conversation.Add(User("note " + i + " " + new string('n', 1_000)));
            }
            var window = new ConversationWindow(20_000);

            var first = window.Prepare(conversation);
            Size(first).Should().BeLessThanOrEqualTo(20_000);
            first[1].GetText().Should().Contain("did not fit", "older carried notes beyond a quarter of the budget are counted, not carried")
                .And.NotContain("note 0 ", "the oldest go first");
            first.Skip(2).Select(m => m.GetText()).Should().Contain(x => x.StartsWith("note 29"), "the newest note is in the kept tail");
            conversation.Add(ToolCall("x"));
            conversation.Add(ToolResult("x", 100));
            window.Prepare(conversation)[2].Should().BeSameAs(first[2], "the cut holds: the note no longer outgrows the budget");
        }

        // Third review: text beside a tool result, and a single block, were cut without a word.
        [Fact]
        public void Text_in_any_user_turn_shape_is_carried()
        {
            var conversation = Run(3, 2_000);
            conversation.Add(ToolCall("q"));
            conversation.Add(new Message { Role = "user", Content = new List<object>
            {
                new { type = "tool_result", tool_use_id = "q", content = new string('r', 2_000) },
                new ContentBlock { Type = "text", Text = "Escalation resolved: use the v2 API." },
            } });
            conversation.Add(new Message { Role = "assistant", Content = new ContentBlock { Type = "text", Text = "ok" } });
            conversation.Add(new Message { Role = "user", Content = new ContentBlock { Type = "text", Text = "Also keep the logs." } });
            conversation.AddRange(Run(8, 2_000).Skip(1));

            var note = new ConversationWindow(12_000).Prepare(conversation)[1].GetText();

            note.Should().Contain("Escalation resolved: use the v2 API.").And.Contain("Also keep the logs.");
            note.Should().NotContain("rrrr", "a tool result's own content is never carried");
        }

        // Fourth review: an anonymous text item beside tool results, and a single restored JSON tool_result object.
        [Fact]
        public void Anonymous_text_is_carried_and_a_restored_tool_result_is_not()
        {
            var conversation = Run(3, 2_000);
            conversation.Add(ToolCall("q"));
            conversation.Add(new Message { Role = "user", Content = new List<object>
            {
                new { type = "tool_result", tool_use_id = "q", content = "result" },
                new { type = "text", text = "Answer: use v2" },
            } });
            conversation.Add(ToolCall("j"));
            conversation.Add(new Message { Role = "user", Content = JsonSerializer.SerializeToElement(
                new { type = "tool_result", tool_use_id = "j", content = new string('L', 3_000) }) });
            conversation.AddRange(Run(8, 2_000).Skip(1));

            var note = new ConversationWindow(12_000).Prepare(conversation)[1].GetText();

            note.Should().Contain("Answer: use v2").And.NotContain("LLLL", "a restored tool result is never carried as the user's text");
        }

        // Third review: an oversized newest text was skipped while older ones were carried.
        [Fact]
        public void The_newest_text_is_carried_cut_and_older_ones_are_counted()
        {
            var conversation = Run(2, 3_000);
            conversation.Add(new Message { Role = "assistant", Content = "?" });
            conversation.Add(User("OLD answer"));
            conversation.Add(new Message { Role = "assistant", Content = "?" });
            conversation.Add(User("NEW " + new string('s', 5_000)));
            conversation.AddRange(Run(4, 3_000).Skip(1));

            var note = new ConversationWindow(16_000).Prepare(conversation)[1].GetText();

            note.Should().Contain("NEW sss").And.Contain("…[cut]").And.NotContain("OLD answer").And.Contain("1 older message(s)");
        }

        // Review: JSON escaping counted '<', '>' and every non-ASCII letter as six characters.
        [Fact]
        public void Code_and_non_ascii_text_are_measured_as_written()
        {
            var text = new string('<', 1_000) + new string('č', 1_000);
            var conversation = new List<Message> { User("the task"), ToolCall("a") };
            conversation.Add(new Message { Role = "user", Content = new List<object> { new { type = "tool_result", tool_use_id = "a", content = text } } });
            conversation.Add(ToolCall("b"));
            conversation.Add(ToolResult("b", 10));

            new ConversationWindow(3_000).Prepare(conversation).Should().BeSameAs(conversation,
                "about 2,400 characters as written fit a 3,000 budget; escaped they measured about 12,000 and were cut");
        }

        // Fifth review: the note went into the first message, which each shape needed its own code for (an image lost its
        // data, an anonymous list could not be sent to OpenAI-style APIs, a JsonObject got no note). It is now a message of
        // its own: the first message goes out as the very same object, whatever its shape.
        public static TheoryData<string> FirstMessageShapes() => new() { "string", "block", "block list", "anonymous list", "json with image", "null" };

        [Theory]
        [MemberData(nameof(FirstMessageShapes))]
        public void The_first_message_goes_out_untouched_and_the_note_follows_it_as_text(string shape)
        {
            var conversation = Run(20, 1_000);
            conversation[0] = new Message
            {
                Role = "user",
                Content = shape switch
                {
                    "string" => "the task",
                    "block" => new ContentBlock { Type = "text", Text = "the task" },
                    "block list" => new List<ContentBlock> { new() { Type = "text", Text = "the task" } },
                    "anonymous list" => new List<object> { new { type = "text", text = "the task" } },
                    "json with image" => JsonSerializer.SerializeToElement(new object[]
                    {
                        new { type = "image", source = new { type = "base64", media_type = "image/png", data = "AAAA" } },
                        new { type = "text", text = "the task" },
                    }),
                    _ => null,
                },
            };

            var sent = new ConversationWindow(8_000).Prepare(conversation);

            sent[0].Should().BeSameAs(conversation[0], "the first message is sent as it is: nothing rebuilt, nothing lost");
            sent[1].Role.Should().Be("user");
            sent[1].Content.Should().BeOfType<string>().Which.Should().Contain("left out", "a string every provider sends");
            sent[2].Role.Should().Be("assistant", "the tail starts at an assistant turn");
        }

        private sealed class Cycle { public Cycle? Self { get; set; } }

        // Fifth review: content JSON cannot write made every call throw once a budget was set.
        [Fact]
        public void Content_json_cannot_write_is_measured_by_its_text_and_never_throws()
        {
            var cycle = new Cycle();
            cycle.Self = cycle;
            var conversation = Run(5, 1_000);
            conversation.Insert(3, new Message { Role = "user", Content = cycle });

            conversation.Insert(5, new Message { Role = "user", Content = new List<ContentBlock> { new() { Type = "text", Text = "x" }, null! } });

            var act = () => new ConversationWindow(4_000).Prepare(conversation);

            act.Should().NotThrow("a cycle, or a null block (seventh review), is measured by its text");
        }

        // Fifth review: carried text was counted raw, while JSON doubles every quote and newline, so the copy went over.
        [Fact]
        public void A_note_full_of_escaped_characters_still_keeps_the_copy_within_the_budget()
        {
            var conversation = Run(2, 3_000);
            for (var i = 0; i < 6; i++)
            {
                conversation.Add(new Message { Role = "assistant", Content = "?" });
                // Quotes and newlines double in JSON; a control character (a terminal's bell, as in captured output) becomes six.
                conversation.Add(User(string.Concat(Enumerable.Repeat("\"q\"\n\u0007", 400))));
            }
            conversation.AddRange(Run(6, 3_000).Skip(1));
            var window = new ConversationWindow(20_000);

            var sent = window.Prepare(conversation);

            window.OverBudget.Should().BeFalse();
            Size(sent).Should().BeLessThanOrEqualTo(20_000);
        }

        private sealed class Counting
        {
            public static int Reads;
            public string Type { get { Interlocked.Increment(ref Reads); return "text"; } }
            public string Text => "counted";
        }

        // Sixth review: every call re-serialized every message (images included), quadratic over a run.
        [Fact]
        public void A_message_is_measured_once_per_run_not_on_every_call()
        {
            var conversation = Run(20, 1_000);
            conversation.Insert(3, new Message { Role = "user", Content = new Counting() });
            var window = new ConversationWindow(8_000);
            Counting.Reads = 0;

            for (var call = 0; call < 10; call++)
            {
                window.Prepare(conversation);
                conversation.Add(ToolCall("n" + call));
                conversation.Add(ToolResult("n" + call, 500));
            }

            Counting.Reads.Should().BeLessThanOrEqualTo(2, "its size once, and its text once when a note needed it");
        }

        // Eighth review: messages before the first user turn were sent uncounted, then dropped uncounted at the first cut.
        [Fact]
        public void Messages_before_the_first_user_turn_are_counted_and_kept()
        {
            var conversation = Run(4, 500);
            conversation.Insert(0, new Message { Role = "assistant", Content = new string('c', 6_000) });
            var window = new ConversationWindow(7_000);

            var sent = window.Prepare(conversation);

            window.LeftOut.Should().BeGreaterThan(0, "6,000 before the task and 4 tool turns do not fit 7,000: they were counted");
            sent[0].Should().BeSameAs(conversation[0], "the leading turn is kept");
            sent[1].Should().BeSameAs(conversation[1]);
            sent[2].GetText().Should().Contain("left out");
        }

        // Ninth review: a hook that compacts a turn assigns new Content, and the cached size went stale.
        [Fact]
        public void A_message_given_new_content_is_measured_again()
        {
            var conversation = Run(4, 500);
            var window = new ConversationWindow(20_000);
            window.Prepare(conversation).Should().BeSameAs(conversation);

            conversation[2].Content = new List<object> { new { type = "tool_result", tool_use_id = "t0", content = new string('z', 30_000) } };

            window.Prepare(conversation).Should().NotBeSameAs(conversation, "the grown turn is measured again, and the copy is cut");
        }

        // Tenth review: a cut through an emoji left a lone surrogate, which some providers refuse.
        [Fact]
        public void A_carried_text_is_never_cut_between_the_halves_of_an_emoji()
        {
            var conversation = Run(2, 3_000);
            conversation.Add(new Message { Role = "assistant", Content = "?" });
            conversation.Add(User(string.Concat(Enumerable.Repeat("😀", 5_000))));
            conversation.AddRange(Run(4, 3_000).Skip(1));

            for (var budget = 15_000; budget < 15_008; budget++)
            {
                var note = new ConversationWindow(budget).Prepare(conversation)[1].GetText();
                for (var i = 0; i < note.Length; i++)
                {
                    if (char.IsHighSurrogate(note[i])) { char.IsLowSurrogate(note[i + 1]).Should().BeTrue(); i++; }
                    else char.IsLowSurrogate(note[i]).Should().BeFalse();
                }
            }
        }

        // Tenth review: an image counted by its base64 data put a run over its budget for good.
        [Fact]
        public void An_image_counts_as_an_estimate_not_its_data()
        {
            var conversation = Run(4, 500);
            conversation[0] = new Message
            {
                Role = "user",
                Content = JsonSerializer.SerializeToElement(new object[]
                {
                    new { type = "image", source = new { type = "base64", media_type = "image/png", data = new string('A', 1_400_000) } },
                    new { type = "text", text = "the task" },
                }),
            };
            var window = new ConversationWindow(40_000);

            window.Prepare(conversation).Should().BeSameAs(conversation, "a screenshot counts about 6,000 characters, not 1.4 million");
            window.OverBudget.Should().BeFalse();
        }

        // Review: a prompt alone over the budget indexed past the end of the conversation.
        [Fact]
        public void A_prompt_alone_over_the_budget_is_sent_as_it_is()
        {
            var alone = new List<Message> { User(new string('p', 50_000)) };
            var afterAssistant = new List<Message> { new() { Role = "assistant", Content = "hello" }, User(new string('p', 50_000)) };

            new ConversationWindow(10_000).Prepare(alone).Should().BeSameAs(alone);
            new ConversationWindow(10_000).Prepare(afterAssistant).Should().BeSameAs(afterAssistant);
        }

        [Fact]
        public void When_even_the_last_turn_is_over_the_budget_that_turn_is_sent()
        {
            var conversation = Run(3, 20_000);

            var window = new ConversationWindow(5_000);
            var sent = window.Prepare(conversation);

            sent.Should().HaveCount(4, "the first message, the note, and the last call with its result: the least that can be sent");
            ToolUseIds(sent).Should().Equal("t2");
            window.OverBudget.Should().BeTrue("the copy is still over the budget, and the window says so");
        }

        // ── the agent ──

        private sealed class RecordingProvider(int turns, int resultSize) : ILlmProvider
        {
            private int _call;
            public List<List<Message>> Sent { get; } = new();
            public string Name => "recording";
            public Action<string, string>? MessageCallback { get; set; }

            public Task<LlmResponse> SendMessageAsync(List<Message> messages, List<Tool> tools, string systemPrompt, CancellationToken cancellationToken = default)
            {
                Sent.Add(messages.ToList());
                _call++;
                if (_call > turns)
                    return Task.FromResult(new LlmResponse { StopReason = "end_turn", Content = new() { new() { Type = "text", Text = "done" } } });
                return Task.FromResult(new LlmResponse
                {
                    StopReason = "tool_use",
                    Content = new() { new() { Type = "tool_use", Id = "c" + _call, Name = "echo", Input = new() { ["n"] = resultSize } } },
                });
            }

            public Task<LlmStreamingResponse> SendMessageStreamingAsync(List<Message> messages, List<Tool> tools, string systemPrompt, CancellationToken cancellationToken = default)
                => throw new NotSupportedException();
        }

        private sealed class EchoTool : Tool
        {
            public override string Name => "echo";
            public override string Description => "returns n characters";
            public override object? InputSchema => new { type = "object" };
            public override Task<string> ExecuteAsync(string workingDirectory, Dictionary<string, object> input, CancellationToken cancellationToken = default)
                => Task.FromResult(new string('y', int.Parse(input["n"].ToString()!)));
        }

        private sealed class TestAgent(ILlmProvider provider, AgentOptions options) : Agent(provider, options)
        {
            protected override string SystemPrompt => "test";
            protected override List<Tool> CreateTools() => [new EchoTool()];
        }

        [Fact]
        public async Task A_run_over_its_budget_keeps_running_with_the_first_message_intact()
        {
            var provider = new RecordingProvider(turns: 30, resultSize: 5_000);
            var agent = new TestAgent(provider, new AgentOptions { MaxConversationCharacters = 40_000, MaxToolResultCharacters = 0, Interactive = false });

            var result = await agent.RunWithOutcomeAsync("the task", maxIterations: 40);

            result.Outcome.Should().Be(AgentRunOutcome.Completed);
            provider.Sent.Should().OnlyContain(call => Size(call) <= 40_000 + 500, "every call within the budget");
            provider.Sent.Should().OnlyContain(call => call[0].GetText().StartsWith("the task"));
            provider.Sent.Last().Count.Should().BeLessThan(result.Conversation.Count, "the last calls sent a trimmed copy");
            result.Conversation[0].GetText().Should().Be("the task", "the run's conversation keeps everything, untouched");
            result.Conversation.Should().HaveCount(62);
        }

        [Fact]
        public async Task The_budget_is_off_by_default()
        {
            new AgentOptions().MaxConversationCharacters.Should().Be(0);
            var provider = new RecordingProvider(turns: 5, resultSize: 50_000);
            var agent = new TestAgent(provider, new AgentOptions { MaxToolResultCharacters = 0, Interactive = false });

            var result = await agent.RunWithOutcomeAsync("the task", maxIterations: 10);

            provider.Sent.Last().Should().HaveCount(result.Conversation.Count - 1, "everything was sent, as before");
        }

        [Fact]
        public void The_option_survives_clone_merge_and_the_dictionary_round_trip()
        {
            var options = new AgentOptions { MaxConversationCharacters = 123_456 };

            options.Clone().MaxConversationCharacters.Should().Be(123_456);
            var merged = new AgentOptions();
            merged.Merge(options);
            merged.MaxConversationCharacters.Should().Be(123_456);
            AgentOptions.FromDictionary(options.ToDictionary()).MaxConversationCharacters.Should().Be(123_456);
        }
    }
}
