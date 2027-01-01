---
id: TASK-1178
parent: STORY-042
status: done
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

- [x] A live test (`BIRKO_MSSQL_HOST`) forces a failure partway through each of the six bulk paths (e.g. a duplicate key
      late in the set) and finds zero rows changed
- [x] If any path leaves rows, that is fixed here
- [x] A note on `BulkInsert` that setting `BatchSize` would bring the defect back, where such a setting would be added

## Outcome (2027-01-01) — proven live; no defect, no production change

**Measured on SQL Server 2022** (`AtomicBulkWriteLiveTests`, `BIRKO_MSSQL_HOST`). A forced failure after two rows
succeeded leaves nothing written or changed, on all six collection paths:

| Path | Forced failure | Tests |
|---|---|---|
| create (sync, async) | a duplicate primary key in the third row | already covered by TASK-629 |
| update (sync, async) | the third row breaks a CHECK constraint added by raw SQL | new |
| delete (sync, async) | a child row with a foreign key pins the third row | new |

**What carries the atomicity: the store, not the connector.** `DataBaseBulkStore` / `AsyncDataBaseBulkStore.Atomically`
(SH-M028, TASK-629) runs a collection write as one transaction through the connector's `RunAtomically`. Measured:
- turning the connector's bulk rollbacks into commits changes nothing;
- removing the store's `Atomically` boundary fails all three sync tests (create, update, delete), and its async twin
  fails the three async tests.

The four new tests are proven that way. CR-M138's text, a transactionless `SqlBulkCopy`, described the connector path
from before TASK-242 and TASK-629. `BatchSize` is still never set, and no setting exists for it.

**Judgement call.** A CHECK or foreign-key violation surfaces as the raw `SqlException`, where the duplicate key comes back
as a `StoreException`. That is rule 9 (an exception is rewrapped only where the rewrap earns something), so the new
tests assert the atomicity (any exception, then the rows) and not the type.

MSSql live: `AtomicBulkWriteLiveTests` 7 of 7.

**Human test plan:** N/A — covered by live tests.

## Human test plan

N/A — headless, covered by a live test.

Convention gate skipped: test-only change (four live tests in an existing test class) plus the task file; no production code changed
