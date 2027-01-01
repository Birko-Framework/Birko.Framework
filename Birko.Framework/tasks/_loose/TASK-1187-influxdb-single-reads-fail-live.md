---
id: TASK-1187
parent: null
status: todo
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

- [ ] `Read(guid)`, `ReadFirst(filter)` and the single `Read(filter)` return the stored entity on both stores, live
- [ ] A filter matching an entity that is not in the first series finds it
- [ ] Live regression tests, red with the old query restored

## Human test plan

N/A — headless, covered by live tests.
