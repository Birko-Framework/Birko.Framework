---
id: TASK-1127
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
priority: P3
assignee: ai
created: 2026-12-23
depends-on: []
blocks: []
findings: [SH-R1223-05]
pr: null
github-issue: null
jira-key: null
---

# ToolOutput's cut can split a surrogate pair, leaving invalid text

## Context

Read from code: `ToolOutput.Cap` and `CapHeadAndTail` cut by UTF-16 index, so a cut can land between the two halves of an emoji; a lone half is invalid JSON when the result is sent. `ConversationWindow` already guards exactly this for its note.

Spec area: `llm-provider-and-agents`. Filed from the 2026-12-23 spec regen ([[EPIC-025]]).

## Acceptance criteria

- [ ] Reproduced with an emoji at the cut point, or closed
- [ ] If real: no cut leaves a lone surrogate (reuse ConversationWindow's guard), with a test

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
