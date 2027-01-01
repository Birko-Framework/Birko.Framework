---
id: TASK-1178
parent: STORY-042
status: todo
priority: P3
assignee: ai
created: 2027-01-01
depends-on: []
blocks: []
findings: [CR-M138]
---

# MSSql bulk writes: a forced mid-bulk failure leaves no rows, proven live

## Context

STORY-042 cluster 1, re-checked 2027-01-01. TASK-242 put `BulkUpdate` / `BulkDelete` (sync and async) on `RunBulk`, which
rolls back its own transaction. `BulkInsert` copies in one batch, because `SqlBulkCopy.BatchSize` is never set, and
`Birko.Data.SQL.MSSql` has no `BatchSize` setting at all. So the partial-rows defect is not reachable by reading the code.
The forced-failure test that proves it was never written.

## Acceptance criteria

- [ ] A live test (`BIRKO_MSSQL_HOST`) forces a failure partway through each of the six bulk paths (e.g. a duplicate key
      late in the set) and finds zero rows changed
- [ ] If any path leaves rows, that is fixed here
- [ ] A note on `BulkInsert` that setting `BatchSize` would bring the defect back, where such a setting would be added

## Human test plan

N/A — headless, covered by a live test.
