---
id: TASK-1155
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
priority: P3
assignee: ai
created: 2026-12-24
depends-on: []
blocks: []
findings: [FIELD-1155]
pr: null
github-issue: null
jira-key: null
---

# TimescaleDB's duplicate-create contract fails intermittently in CI: the table has a primary key it should not

## Context

CI `live-tests` on `fc27392c` (2026-12-24, attempt 1) failed three TimescaleDB contract cases
(`Contract_Create_of_a_stored_guid_is_refused_and_the_stored_entity_is_kept`, its async and bulk twins): the fixture
declares `RefusesDuplicateCreate => false` (TASK-567: a hypertable cannot carry a Guid key), yet the second create of a
Guid failed with `23505 duplicate key value violates unique constraint "UpdateMissSyncRows_pkey"`. Attempt 2 passed, and
all 254 TimescaleDB tests pass locally (TimescaleDB on Docker). So in that run the table had a primary key the fixture
assumes it lacks: an order dependency (something created the table first with another shape) or a shared table name.

**Not reproduced (2026-12-26):** 8 full TimescaleDB suite runs under 8 CPU burners on Docker
(`timescale/timescaledb:latest-pg16`, as CI), 254/254 each. The table names are used only by the four providers' own
update-miss contracts, each in its own process and run database, and CI runs TimescaleDB as its own container on 5433, so
no cross-suite collision explains it. Left open (rule 54): adopt no fix until the mechanism is found; if it recurs in CI,
capture the table's DDL (`\d "UpdateMissSyncRows"`) in that run.

## Acceptance criteria

- [ ] Find where `UpdateMissSyncRows` / `UpdateMissAsyncRows` can be created with a primary key on the CI run's database
- [ ] Make the contract independent of that (its own table, or a dedicated database per class as TASK-306 did), with a
      deterministic test

## Human test plan

N/A — fully covered by automated tests.

## Second CI occurrence (2026-12-27, run on `267cff00`)

The same two tests failed again: `TimescaleDBUpdateMissContractTests.Contract_Create_of_a_stored_guid_is_refused…` and
its bulk twin. New evidence from the stack: the failing call is the test's **first** `Create`, of a `Guid.NewGuid()`, so
no other row can hold that key, yet the insert failed on `UpdateMissSyncRows_pkey` (23505). The insert ran inside
`RunCommandTransaction`'s retry (`RetryAttempt` frame); `EnsureSchemaAndReport` only rethrew it (line 736, the
not-missing-table branch). **Hypothesis, not adopted (rule 54):** an earlier attempt of the same insert was applied, and a
retry ran after an error classified as not-applied (TimescaleDB's concurrent chunk creation deadlocks are a known source,
and a deadlock is retried as not-applied). To confirm: log the attempt number and the first attempt's error (e.g. enable
`Include Error Detail` in the CI connection string and record `RetryAttempt` failures), or reproduce with concurrent
inserts into a fresh hypertable.
