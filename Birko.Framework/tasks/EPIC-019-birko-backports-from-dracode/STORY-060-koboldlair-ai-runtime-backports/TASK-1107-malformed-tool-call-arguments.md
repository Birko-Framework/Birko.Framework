---
id: TASK-1107
parent: STORY-060
feature: FEATURE-026
status: done
priority: P1
assignee: ai
created: 2026-12-19
depends-on: []
blocks: []
related: [TASK-1100, TASK-1105]
findings: [FIELD-1097]
pr: null
github-issue: null
jira-key: null
---

# A tool call whose arguments are not valid JSON fails the whole reply, or runs the tool with no arguments

## Context

From DraCode TASK-294 (CR-25), filed 2026-12-19, and checked against Birko 20e07f6c. A model sometimes writes a
tool call's `arguments` string as broken JSON. Local servers (vLLM, llama.cpp) and Z.AI do it often enough to cost
DraCode whole Kobold runs. The OpenAI-style providers handle it in three different ways, and none of them tells the
model what went wrong:

- **The whole reply fails.** The arguments are parsed inside the try that covers the whole response, so one bad
  call turns the reply into `LlmResponse.Error(..., InvalidResponse)`. The run ends, every other call in the reply is
  lost, and DraCode retries the task from its checkpoint. This happens in:
  - `Birko.AI/Providers/LlmProviderBase.cs`, the shared OpenAI-style parse (about line 496, used by vLLM, SGLang and
    llama.cpp);
  - `Birko.AI.Providers/Providers/OpenAiProvider.cs` (about line 97);
  - `OllamaProvider.cs` (about line 135, arguments sent as a string).
- **The tool runs with no arguments.** `ZAiProvider.cs` (about line 237) catches the `JsonException`, sends an
  `error` message and runs the call with an empty dictionary. The tool then answers about a missing argument
  ("content is required"), which is not the real fault, so the model is likely to repeat the same broken call.
- **The tool gets one `_raw` argument.** The streaming parses (`LlmProviderBase.cs` about line 907, and
  `ClaudeProvider.cs` about line 462) pass `{ "_raw": "<the text>" }`, which reaches the tool as an unknown
  argument. The result is the same misleading answer.

Claude's non-streaming parse and Gemini's receive the input as a JSON object, not a string, so they are not
affected.

## Acceptance criteria

- [x] A tool call whose arguments do not parse reaches the agent marked as unparsed: its id, its name, the raw text
      (capped) and the parser's error. This is the same on every provider path: sync and streaming,
      OpenAI-style, Z.AI, Ollama, and Claude streaming.
- [x] The agent does not run that tool. It answers the call with a tool result that says the arguments were not
      valid JSON, quotes the parser's error, and asks for the call to be sent again. The run goes on.
- [x] The other tool calls of the same reply run as usual, and each gets its own result.
- [x] A reply whose only fault is a bad tool call is no longer `InvalidResponse`. A reply that cannot be read at all
      still is.
- [x] Tests:
  - each provider path parses a reply holding one good call and one broken call;
  - an agent run with a scripted provider survives the broken call, and the next turn's tool results contain the
    error for that call and the good call's result.

## Out of scope

- Tool calls written as plain text instead of a call (DraCode counts these as incomplete runs, under its TASK-288).
- Repairing broken JSON automatically, such as closing brackets or removing trailing commas. The model is told what
  failed and sends the call again.

## Human test plan

N/A — fully covered by automated tests.

## Outcome (2026-12-19)

**Built:** `ContentBlock.ToolUse(id, name, arguments)` (Birko.AI.Contracts), from the arguments text or the JSON value as
the reply carried it: a string is parsed, an object used as written (some servers send one), missing or null is no
arguments; broken JSON, a literal `null` or any other kind marks the call (`InputError`, `RawInput` capped at 2,000,
an empty `Input`; both `[JsonIgnore]`, and every provider builds requests field by field, so neither reaches a
request). Every path that read arguments as text builds through it: the shared OpenAI-style sync and streaming parses
(vLLM, SGLang, llama.cpp, Azure, Copilot, the compatible family), OpenAI, Z.AI, Ollama, Claude streaming. Claude's
non-streamed reply and Gemini's carry an object and are unchanged. The agent answers a marked call with
"Error: the arguments of this {name} call are not valid JSON ({error}), so the tool was not run. Send the call again
with its arguments as one valid JSON object." plus the text received, never runs it, runs the reply's other calls and
goes on; `ToolCallStarted` / `ToolCallFinished` carry `InputError` (init-only, no signature change).

**Split:** with the six production files at HEAD (the new `ContentBlock` kept, the tests use it), all six provider-path
tests fail and the agent test fails (the broken call ran the tool with no arguments, which threw); the builder's rules
and "an unreadable reply is still InvalidResponse" are pins. Review: arguments sent as an object were read as none (the
tool ran empty) and OpenAI's parse still failed on one; a literal `null` ran the tool empty; hooks were told a refused
call ran. Against the pre-review code, `Arguments_sent_as_an_object_are_used_and_other_kinds_are_marked` fails on all
three providers and `Hooks_can_tell_a_refused_call_from_a_run` fails. Second review: an escaped lone surrogate in the
arguments threw past the parse (invalid text is `ArgumentException` / `InvalidOperationException`, not `JsonException`)
and failed the reply: caught, and the streamed fragment kept raw (`A_lone_surrogate_in_the_arguments_marks_the_call` fails
without it); an unknown tool with broken arguments was told to resend its arguments: "Unknown tool" comes first
(`An_unknown_tool_is_said_before_its_broken_arguments` fails without it). Third review: Ollama still read the arguments its own
way, so an array ran the tool empty and a lone surrogate failed the reply: it now passes the JSON value to the same
builder (`Ollama_marks_an_array_and_a_lone_surrogate` fails against the earlier Ollama).

**Tests:** `Task1107BrokenToolArgumentsTests` (Birko.AI.Providers.Tests, 13), `Task1107UnparsedToolCallTests` (Birko.AI.Tests,
3); the eight suites that import Birko.AI, its Contracts or its Providers green.
