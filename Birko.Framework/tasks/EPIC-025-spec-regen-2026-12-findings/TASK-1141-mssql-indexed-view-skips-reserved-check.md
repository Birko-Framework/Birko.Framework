---
id: TASK-1141
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
priority: P3
assignee: ai
created: 2026-12-24
depends-on: []
blocks: []
findings: [SH-R1224-05]
pr: null
github-issue: null
jira-key: null
---

# SQL Server CreateIndexedView skips the reserved-column-name check

## Context

Read from code: `CreateIndexedView` builds its body through `ViewSelectSqlBuilder` directly, so the TASK-872 `RequireUsableViewColumnNames` refusal is skipped and SQL Server's own error comes back instead of the named one (loud, not silent).

Spec area: `views-and-aggregation`. Filed from TASK-1134's full regen (2026-12-24, [[EPIC-025]]); specced as it is,
not measured.

## Acceptance criteria

- [ ] Reproduced on the live SQL Server suite, or closed
- [ ] If real: the indexed view refuses as `CreateView` does, with a test

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
