---
id: TASK-1147
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: cancelled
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

## Outcome (2026-12-24): falsified, cancelled

Measured live on TimescaleDB (the only provider with a time-bucket function; every other SQL provider refuses a bucket,
TASK-706): an hourly bucket over an `IsUtc` column came back `2026-01-01T10:00:00Z` / `11:00:00Z`, `DateTimeKind.Utc`,
equal to the in-memory aggregation's buckets. The raw `reader.GetValue` read the regen flagged is real, but the column is
`timestamptz` on PostgreSQL, which Npgsql already reads as a UTC `DateTime`, and `time_bucket` keeps the type, so
reading it through the column's reader would change nothing. No fix.

`Task1147TimeBucketUtcKindLiveTests` is kept as a contract pin (it never failed): it would catch a provider or driver
change that loses the Kind.

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
