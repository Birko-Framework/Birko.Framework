---
id: TASK-1142
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
priority: P3
assignee: ai
created: 2026-12-24
depends-on: []
blocks: []
findings: [SH-R1224-06]
pr: null
github-issue: null
jira-key: null
---

# DropViews stops partway on a whitespace-only name

## Context

Read from code: `DropViews(Async)` skips only null or empty names, but `DropView` refuses whitespace-only ones, so one whitespace entry throws after the earlier views were already dropped.

Spec area: `views-and-aggregation`. Filed from TASK-1134's full regen (2026-12-24, [[EPIC-025]]); specced as it is,
not measured.

## Acceptance criteria

- [ ] Reproduced, or closed
- [ ] If real: a whitespace name is skipped or refused before anything is dropped (decide which), with a test

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
