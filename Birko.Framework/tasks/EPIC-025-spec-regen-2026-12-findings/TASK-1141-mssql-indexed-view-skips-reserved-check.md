---
id: TASK-1141
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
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

- [x] Reproduced on the live SQL Server suite, or closed
- [x] If real: the indexed view refuses as `CreateView` does, with a test

## Outcome (2026-12-24)

**Real, reproduced live** (SQL Server 2022 on Docker): `CreateIndexedView` of a view with a column `Key` got SQL Server's
own `SqlException`, "Incorrect syntax near the keyword 'Key'", because `BuildSchemaBindingSelectSql` called the shared
`ViewSelectSqlBuilder` directly and skipped TASK-872's `RequireUsableViewColumnNames`, which `CreateView` runs.

**Fix:** the SCHEMABINDING builder runs `RequireUsableViewColumnNames` first, so the indexed view (sync and async) is
refused by name with `NotSupportedException` before anything is sent.

**Pinned:** `Task1141IndexedViewReservedColumnTests` (sync and async), failing on the old code with the `SqlException`
against the live server; it needs no server once fixed. MSSql.View 24/24 (live). Spec `views-and-aggregation`
respecced.

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
