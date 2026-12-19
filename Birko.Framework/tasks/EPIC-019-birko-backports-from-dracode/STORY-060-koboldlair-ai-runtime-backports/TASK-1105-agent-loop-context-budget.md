---
id: TASK-1105
parent: STORY-060
feature: null
status: todo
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

- [ ] Before each model call the conversation is trimmed to a size budget (`AgentOptions`, characters or estimated
      tokens; 0 = off), keeping the first user message and never splitting a tool call from its result (reuse the
      TASK-535 rules); what was dropped is said once in the conversation
- [ ] A context-window rejection is its own `LlmFailureKind` (appended with the next number; pinned values), recognised
      per provider (OpenAI `context_length_exceeded`, Anthropic's "prompt is too long", Gemini, the OpenAI-compatible
      servers), and is not retried unchanged
- [ ] Tests: a run whose tool results exceed the budget keeps running with the first message intact; each provider's
      context-length reply classifies as the new kind

## Out of scope

- Summarising older turns with a model call
- DraCode's first-prompt budget (DraCode TASK-296)

## Human test plan

N/A — fully covered by automated tests.
