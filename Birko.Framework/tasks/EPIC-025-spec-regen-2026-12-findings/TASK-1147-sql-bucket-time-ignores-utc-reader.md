---
id: TASK-1147
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
priority: P3
assignee: ai
created: 2026-12-24
depends-on: []
blocks: []
findings: [SH-R1224-11]
pr: null
github-issue: null
jira-key: null
---

# SQL aggregation reads bucket_time raw, ignoring a UTC column's reader

## Context

Read from code: the SQL `SelectAggregate` reads `bucket_time` with `reader.GetValue`, while group keys use the column's own reader, so a `[UtcField]` column's `DateTimeKind` is not applied to the bucket; the in-memory aggregation keeps it.

Spec area: `views-and-aggregation`. Filed from TASK-1134's full regen (2026-12-24, [[EPIC-025]]); specced as it is,
not measured.

## Acceptance criteria

- [ ] Reproduced on SQLite (a UTC column bucketed by hour), or closed
- [ ] If real: the bucket is read like the column, with a test

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
