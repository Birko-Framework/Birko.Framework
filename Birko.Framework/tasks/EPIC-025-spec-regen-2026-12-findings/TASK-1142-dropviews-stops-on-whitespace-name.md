---
id: TASK-1142
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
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

- [x] Reproduced, or closed
- [x] If real: a whitespace name is skipped or refused before anything is dropped (decide which), with a test

## Outcome (2026-12-24)

**Real.** `DropViews(Async)` filtered with `IsNullOrEmpty`, so a whitespace name reached `DropView`, which refuses it with
`ArgumentException`, after the views listed before it had already been dropped.

**Decided: skip, not refuse.** The method's documented intent was to skip blank names; a whitespace name is blank, and
skipping keeps the batch whole. Refusing the whole batch up front was the alternative; it would turn a list a caller
built with a stray entry into a failure for no gain.

**Fix:** `IsNullOrWhiteSpace`, sync and async.

**Pinned:** `Task1142DropViewsBlankNameTests` (SQLite, sync and async: both views dropped, no throw), both failing on
the old code. SQL.Views 4057. Spec `views-and-aggregation` respecced.

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
