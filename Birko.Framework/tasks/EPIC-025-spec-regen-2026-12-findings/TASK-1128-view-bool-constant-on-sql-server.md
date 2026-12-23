---
id: TASK-1128
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
priority: P2
assignee: ai
created: 2026-12-23
depends-on: []
blocks: []
findings: [SH-R1223-06]
pr: null
github-issue: null
jira-key: null
---

# A view built on SQL Server still writes boolean join constants as TRUE/FALSE

## Context

Read from code: `ViewSqlGenerator` passes no bool-literal renderer to `ViewSelectSqlBuilder`, so a bool join constant renders as `TRUE`/`FALSE` even with a SQL Server connector. TASK-717 measured SQL Server refusing that literal.

Spec area: `migrations`. Filed from the 2026-12-23 spec regen ([[EPIC-025]]).

## Acceptance criteria

- [ ] Reproduced on the live SQL Server suite (a view whose join compares a bool to a constant), or closed with the evidence
- [ ] If real: the constant renders in the connector's dialect (1/0 on SQL Server), with a live test

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
