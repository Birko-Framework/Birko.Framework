---
id: TASK-1187
parent: null
status: done
priority: P1
assignee: ai
created: 2027-01-01
depends-on: []
blocks: []
related: [TASK-720, TASK-1182]
findings: [FIELD-1187]
pr: null
github-issue: null
jira-key: null
---

# InfluxDB: a read by id, ReadFirst and the single Read(filter) throw against a real server

## Context

Found while building TASK-1182, measured 2027-01-01 against the live InfluxDB 2 container. Two documents were written
through `InfluxDBStore<Doc>` in today's layout (no layout declaration):

| Call | Result |
|---|---|
| `Read()` (bulk) | 2 |
| `Read(guid)` | throws `runtime error: last: no column "_value" exists` |
| `ReadFirst(x => x.Name == "b")` | throws the same |
| `IReadStore.Read(x => x.Name == "b")` | throws the same |

**Mechanism.** The read by id and the single read by filter end in `pivot(...) |> last()`. `last()` reads the `_value`
column by default, and a pivot removes `_value`, so InfluxDB refuses the query. The TASK-720 tests read by id only
through a fake query API, and no live test ever read by id with data stored, so this was never caught.

A second defect sits in the same single read: it maps only `records[0]`, the first table. In today's layout every entity
is its own series, so its own table, and an entity matched by the filter in any other table reads as null. This cannot
be observed until the `last()` defect is fixed.

Both stores, sync and async, carry both defects. Repositories and anything else that reads an InfluxDB entity by id
inherit them. The opt-in layout (EPIC-026) is not affected: TASK-1182 reads it with its own query.

## Acceptance criteria

- [x] `Read(guid)`, `ReadFirst(filter)` and the single `Read(filter)` return the stored entity on both stores, live
- [x] A filter matching an entity that is not in the first series finds it
- [x] Live regression tests, red with the old query restored

## Outcome (2027-01-01)

**The fix.** On a real InfluxDB, in the original layout, a read by id now takes the series' latest point with
`last(column: "_time")`. Before, it used `last()`, which reads `_value`, a column the pivot had removed, so the server
refused the query. A single read by filter (`ReadFirst`, `IReadStore.Read(filter)`) now runs the bulk read's query (every
entity's latest point, one table), and both stores map every table returned instead of `records[0]`. Both stores, sync
and async.

**Proof.** `Task1187InfluxSingleReadLiveTests`, 3 live tests: three entities, each read by id, by `ReadFirst` and by the
single `Read(filter)`; a missing id and an unmatched filter; an updated entity read as its latest point.

| Break | Result |
|---|---|
| the read by id back to `last()` | 4 of 9 failed (the TASK-1182 pin included) |
| the single read back to a per-series query | only the pin failed: with every table mapped, a per-series query is also correct |
| the store back to `records[0]` | passes, because the fixed query returns one table. **A contract pin, not evidence** |
| per-series query **and** `records[0]` together, the second defect as filed | `ReadFirst` of an entity outside the first series returned null |

**Judgement call.** The single read uses the bulk query, not a per-series `last(column)`. One query shape serves both
layouts and the bulk read, which is already live-tested. Mapping every table stays as a guard.

**Pin updated.** TASK-1182's pin on the original layout's read-by-id and single-read queries pinned the broken queries.
It now pins the corrected ones; the count and the bulk read are unchanged.

**Regression:** `Birko.Data.InfluxDB.Tests` 127 of 127 live.

**Human test plan:** N/A — headless, covered by live tests.

## Human test plan

N/A — headless, covered by live tests.

Convention gate: clean (generic + verify-birko-conventions)
