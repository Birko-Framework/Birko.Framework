---
id: TASK-1139
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
priority: P2
assignee: ai
created: 2026-12-24
depends-on: []
blocks: []
findings: [SH-R1224-03]
pr: null
github-issue: null
jira-key: null
---

# SqlViewManager.RefreshAsync is not virtual, so a materialized or indexed view is never refreshed

## Context

Read from code: `SqlViewManager.RefreshAsync` is a no-op whose comment says derived classes override it for PostgreSQL materialized and SQL Server indexed views, but it is not `virtual`; a subclass can only re-implement the interface method, and the manager itself never refreshes a materialized view.

Spec area: `views-and-aggregation`. Filed from TASK-1134's full regen (2026-12-24, [[EPIC-025]]); specced as it is,
not measured.

## Acceptance criteria

- [ ] Reproduced on PostgreSQL (a materialized view read after a source change through the manager), or closed
- [ ] If real: refresh works through the manager for the providers that need it, with a test

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
