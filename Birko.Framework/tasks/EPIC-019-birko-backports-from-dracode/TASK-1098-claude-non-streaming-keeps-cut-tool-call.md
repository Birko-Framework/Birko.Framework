---
id: TASK-1098
parent: EPIC-019
feature: FEATURE-026
status: done
priority: P2
assignee: ai
created: 2026-12-18
depends-on: []
blocks: []
related: [TASK-716]
findings: [FIELD-1093]
pr: null
github-issue: null
jira-key: null
---

# Claude's non-streaming parse keeps a tool call the output limit cut off

## Context

Found by DraCode while fixing its TASK-295 (2026-12-18), read in the code, **not measured** against the API.

TASK-716 stopped Claude's streaming parse from keeping a tool call cut by `max_tokens`
(`Birko.AI.Providers/Providers/ClaudeProvider.cs`, about line 508: "not when the token limit cut the message off"),
matching the OpenAI-style parsers (SH-M160 / M161). The non-streaming parse (about line 140-160) still adds every
`tool_use` block whatever the stop reason. So a non-streamed Claude reply cut at the limit carries a `tool_use` whose
input may be incomplete, and `Agent` keeps it in the conversation as the assistant turn (`Agent.cs`, about line 281)
when it returns `Truncated`. A caller that continues that conversation sends a `tool_use` with no `tool_result`, which
the API refuses.

DraCode works around it: `Kobold.WithoutCutToolCalls` drops the cut turn's tool calls before continuing (DraCode
TASK-295). Other consumers that continue after `Truncated` have no such guard.

## Acceptance criteria

- [x] Measure what the Messages API returns for a reply cut inside a `tool_use` (is the input parseable, partial or
      absent?) and record it.
- [x] The non-streaming parse drops `tool_use` blocks when `stop_reason` is `max_tokens`, as the streaming parse does.
- [x] Test: a non-streamed `max_tokens` response with a `tool_use` block yields no `tool_use` content. Red before the
      change.
- [x] Recent Updates entry; DraCode's workaround named as removable (it stays harmless).

## Out of scope

- Continuing a run after `Truncated` in `Agent` itself (a consumer's choice; DraCode does it in its Kobold).

## Human test plan

N/A — fully covered by automated tests.

## Implementation plan

_Populated by `/tasks plan TASK-1098` — leave empty until then._

## Outcome

**Measured from the documentation, not live:** no Anthropic credential is configured here (`ANTHROPIC_API_KEY` unset), so
the API's answer is taken from its docs. The stop-reasons page (platform.claude.com, "Incomplete tool use blocks") says a
`max_tokens` reply can contain "an incomplete tool use block" and is to be retried with a higher `max_tokens`; the API
reference notes such an input "usually parses as a valid partial object", so only the stop reason tells. The same page
lists `model_context_window_exceeded` ("the response filled the model's context window"; Claude 4.5+ without opt-in),
to be treated as truncated.

**Fix** (`ClaudeProvider`): `IsCutOff(stopReason)` — `max_tokens` or `model_context_window_exceeded` — and neither parse,
streamed or not, returns a `tool_use` block for a cut-off reply. `EnsureCutOffContent` drops blank text from such a reply
and, if nothing is left, adds a short note (as the docs' truncation example appends one), so the conversation never holds
an assistant turn the API refuses (empty, or an empty text block).

**Tests** (`Task716ResponseParsingTests`): 5 new — the non-streamed cut call dropped (text kept), the turn ending on its
call keeps it (pin), a context-window cut with only a call keeps a note (non-streamed and streamed), blank text plus a cut
call keeps only the note. Split (ClaudeProvider reverted to HEAD): the 3 cut-off facts measured then fail; the blank-text
fact was added after; the pin passes. Provider suite 280/280; Birko.AI.Agents 86, Birko.AI 108.

**Merge gate, correctness: two passes.** Pass 1: an empty assistant turn after dropping the only block (fixed: the note);
`model_context_window_exceeded` (fixed in the provider). Pass 2: blank text beside the cut call (fixed). **Not changed,
deliberately:** the `Agent` still reports `model_context_window_exceeded` as `UnexpectedStop`, not `Truncated` — a caller
that continues after `Truncated` (DraCode) would continue into a full context window and fail again; offered to the user
as a decision. **Decided 2026-12-18 (the user): keep `UnexpectedStop`**, after measuring DraCode: on `Truncated` it
continues once or twice with a note about the *output* limit ("write in parts"), which cannot help a full context window
(the conversation plus the note exceeds it, so the retry is refused or cut again) and costs a full window of input per
attempt; on `UnexpectedStop` it fails the run at once. The API's exact answer to such a retry was not measured live (no
credentials here).

DraCode's `Kobold.WithoutCutToolCalls` (its TASK-295) is now redundant and harmless.

## Progress log

- 2026-12-18 picked (the user: "do 1098")
- 2026-12-18 measured from the docs (no key), fixed, 5 tests, two review passes; spec llm-provider-and-agents and Recent Updates
