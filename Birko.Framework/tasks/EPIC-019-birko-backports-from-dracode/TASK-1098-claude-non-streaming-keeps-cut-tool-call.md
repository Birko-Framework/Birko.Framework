---
id: TASK-1098
parent: EPIC-019
feature: null
status: todo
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

- [ ] Measure what the Messages API returns for a reply cut inside a `tool_use` (is the input parseable, partial or
      absent?) and record it.
- [ ] The non-streaming parse drops `tool_use` blocks when `stop_reason` is `max_tokens`, as the streaming parse does.
- [ ] Test: a non-streamed `max_tokens` response with a `tool_use` block yields no `tool_use` content. Red before the
      change.
- [ ] Recent Updates entry; DraCode's workaround named as removable (it stays harmless).

## Out of scope

- Continuing a run after `Truncated` in `Agent` itself (a consumer's choice; DraCode does it in its Kobold).

## Human test plan

N/A — fully covered by automated tests.

## Implementation plan

_Populated by `/tasks plan TASK-1098` — leave empty until then._
