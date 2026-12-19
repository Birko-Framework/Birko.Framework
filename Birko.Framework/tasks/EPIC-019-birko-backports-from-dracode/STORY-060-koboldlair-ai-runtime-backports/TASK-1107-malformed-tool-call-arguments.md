---
id: TASK-1107
parent: STORY-060
feature: null
status: todo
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

- [ ] A tool call whose arguments do not parse reaches the agent marked as unparsed: its id, its name, the raw text
      (capped) and the parser's error. This is the same on every provider path: sync and streaming,
      OpenAI-style, Z.AI, Ollama, and Claude streaming.
- [ ] The agent does not run that tool. It answers the call with a tool result that says the arguments were not
      valid JSON, quotes the parser's error, and asks for the call to be sent again. The run goes on.
- [ ] The other tool calls of the same reply run as usual, and each gets its own result.
- [ ] A reply whose only fault is a bad tool call is no longer `InvalidResponse`. A reply that cannot be read at all
      still is.
- [ ] Tests:
  - each provider path parses a reply holding one good call and one broken call;
  - an agent run with a scripted provider survives the broken call, and the next turn's tool results contain the
    error for that call and the good call's result.

## Out of scope

- Tool calls written as plain text instead of a call (DraCode counts these as incomplete runs, under its TASK-288).
- Repairing broken JSON automatically, such as closing brackets or removing trailing commas. The model is told what
  failed and sends the call again.

## Human test plan

N/A — fully covered by automated tests.
