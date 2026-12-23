---
id: TASK-1105
parent: STORY-060
feature: FEATURE-026
status: done
priority: P1
assignee: ai
created: 2026-12-19
depends-on: []
blocks: []
related: [TASK-1100, TASK-535, TASK-531]
findings: [FIELD-1096]
pr: null
github-issue: null
jira-key: null
---

# An agent's conversation grows without bound during a run, and a context-length rejection reads as a plain bad request

## Context

From DraCode TASK-296 (CR-27), filed 2026-12-19. TASK-1100 capped each tool result and stopped `list_files` /
`search_code` walking `.git`, `node_modules`, `bin` and `obj`. Two parts of that finding remain, and both live in
Birko's agent loop, which every consumer's agents run through:

- **No size budget per call.** `Agent` (`Birko.AI/Agents/Agent.cs`, the loop around `SendMessageAsync`, about line 380)
  sends the whole conversation every turn. `ConversationTrimmer` (TASK-535) counts messages, not size, and DraCode calls
  it only when saving a checkpoint. A long run of 30,000-character tool results still overflows the model's context.
- **The overflow is not named.** The provider's 400 for a prompt over its context window classifies as
  `LlmFailureKind.BadRequest` (TASK-531), the same as a malformed request, so a consumer cannot tell "too long, trim and
  retry" from "broken, give up". DraCode fails the task.

## Acceptance criteria

- [x] Before each model call the conversation is trimmed to a size budget (`AgentOptions`, characters or estimated
      tokens; 0 = off), keeping the first user message and never splitting a tool call from its result (reuse the
      TASK-535 rules); what was dropped is said once in the conversation
- [x] A context-window rejection is its own `LlmFailureKind` (appended with the next number; pinned values), recognised
      per provider (OpenAI `context_length_exceeded`, Anthropic's "prompt is too long", Gemini, the OpenAI-compatible
      servers), and is not retried unchanged
- [x] Tests: a run whose tool results exceed the budget keeps running with the first message intact; each provider's
      context-length reply classifies as the new kind

## Out of scope

- Summarising older turns with a model call
- DraCode's first-prompt budget (DraCode TASK-296)

## Human test plan

N/A — fully covered by automated tests.

## Outcome (2026-12-19)

**The user's decisions:** characters, **off by default** (0), after asking both consumers: Symbio runs no long agent
conversations (either is fine), DraCode recommends off (its models' windows reach 1M tokens; it sets a budget per model in
its TASK-327). Only the copy sent is trimmed, in steps; the run's conversation keeps everything. Context-window
rejections recognised from codes first, then each provider's documented phrase on a 400 or 413 only (an exception to
TASK-531's "never the text", recorded as one). The agent does not recover by itself: it reports the new kind. Left-out
user text is carried in the note (DraCode's point: a person's answers arrive mid-run as user turns).

**Built:**
- `AgentOptions.MaxConversationCharacters` (Clone, Merge, FromDictionary, ToDictionary).
- `ConversationWindow` (Birko.AI.Contracts), one per run in `Agent`'s loop. Over the budget it sends the messages up to
  and including the first user turn untouched, then a plain-text note message (how many were left out, and the text
  blocks of left-out user turns: at most a quarter of the budget, newest first, cut, older ones counted), then a tail
  from an assistant turn. Cut to 3/4 and held across calls (prompt caching); when no cut fits, the smallest copy and
  `OverBudget` (the agent warns). Sizes are each message's JSON as written (`ConversationCheckpoint.MeasuredLength`),
  measured once per run (re-measured when a message or its Content is replaced; an edit inside the same Content object is
  not seen), and measuring never throws.
- `LlmFailureKind.ContextWindowExceeded = 12`: `LlmProviderBase.ClassifyResponse` (400/413) and the OpenAI-style 200-body
  error, Claude's error object, Z.AI's 200-body error. Codes: `context_length_exceeded`, `exceed_context_size_error`,
  `request_too_large`, `model_max_prompt_tokens_exceeded`, `1261`; phrases: "prompt is too long", "maximum context
  length", "exceeds the maximum number of tokens allowed", "exceeds the available context size", "exceed context
  limit", "prompt token count of", "prompt exceeds max length". Copilot's and Z.AI's are from their published shapes,
  **not measured live**.

**Split:** with `Agent.cs`, `LlmProviderBase.cs` and `ClaudeProvider.cs` at HEAD, the agent run test fails (1 of 9 at
the time) and 19 of 23 provider tests fail; the rest pin new API (`ConversationWindow`, the enum value) or are the
"other failures keep their kind" pins. Ten review passes; every finding fixed and its test shown failing without the fix
(against the previous window or with the fix undone): restored JSON content, the missing Anthropic phrase, the uncapped
note, escaped sizing, a lone prompt over the budget, every content shape (the note became its own message, TASK-546
having measured that two user turns in a row are accepted or merged everywhere), unserialisable content, exact note
sizing (raw counting reached 22,874 against 20,000), the per-call re-measuring (20 reads, now 2), a null block, leading
messages, Copilot/Z.AI codes, 200-body errors, replaced Content, a cut between the halves of an emoji, and an image or
document counted by its base64 data (now an estimate: 6,000 characters each, about 1,600 tokens at about 3.5 a token;
an image's real cost depends on the model and its size). Not provable: the smallest-copy fallback (a later cut is
almost never larger).

**Tests:** `Task1105ConversationBudgetTests` (Birko.AI.Tests), `Task1105ContextWindowTests` (Birko.AI.Providers.Tests);
the eight suites that import Birko.AI, its Contracts or its Providers are green; the solution builds.
