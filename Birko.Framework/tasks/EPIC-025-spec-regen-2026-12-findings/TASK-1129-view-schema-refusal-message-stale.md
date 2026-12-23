---
id: TASK-1129
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
priority: P3
assignee: ai
created: 2026-12-23
depends-on: []
blocks: []
findings: [SH-R1223-07]
pr: null
github-issue: null
jira-key: null
---

# The view generator's refusal for a schema-scoped table still says it has no connector

## Context

Read from code: the refusal for a view over a table declared in a schema says "this generator has no connector to render it", but `CreateView` now always passes the migration's connector (TASK-891 and after). The refusal still works; its message misleads.

Spec area: `migrations`. Filed from the 2026-12-23 spec regen ([[EPIC-025]]).

## Acceptance criteria

- [ ] The message says why it is refused as things are now
- [ ] A test pins the message

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
