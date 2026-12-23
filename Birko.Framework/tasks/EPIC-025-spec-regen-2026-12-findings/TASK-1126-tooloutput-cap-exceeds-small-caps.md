---
id: TASK-1126
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
priority: P3
assignee: ai
created: 2026-12-23
depends-on: []
blocks: []
findings: [SH-R1223-04]
pr: null
github-issue: null
jira-key: null
---

# ToolOutput.Cap exceeds a small cap: below about 250 characters the note alone is longer than the room left

## Context

Read from code: `ToolOutput.Cap` and `CapHeadAndTail` promise the result, note included, never exceeds the cap, but for small caps the reserve leaves less room than the note needs, so the result is longer than the cap.

Spec area: `llm-provider-and-agents`. Filed from the 2026-12-23 spec regen ([[EPIC-025]]).

## Acceptance criteria

- [ ] Reproduced with caps around 50, 100 and 250, or closed
- [ ] If real: the result never exceeds the cap at any size (a shorter note, or a documented minimum cap that is refused below), with tests at the boundaries

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
