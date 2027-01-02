---
id: TASK-1192
parent: null
status: done
priority: P3
assignee: ai
created: 2027-01-02
depends-on: []
blocks: []
related: [TASK-1173]
findings: [FIELD-1192]
pr: null
github-issue: null
jira-key: null
---

# The live job-queue tests create a database per test and never drop it

## Context

Found on 2027-01-02, running the store suites against the local RavenDB container. It held 166 leftover test
databases, and unrelated suites then timed out on the server ("Waited for 00:00:15 for task with index …"). TASK-1173
measured the same slowdown once before, with 334 databases.

- The RavenDB job-queue tests (`JobQueueLiveTests`, `Task665RavenClaimLiveTests`) and the MongoDB `JobQueueLiveTests`
  build a `birko_jobs_<guid>` database for every test and never drop it. The local MongoDB held 357 of them.
- `RavenLive` (the `birko-task555-*` databases) does delete, but best-effort: a delete the server does not confirm in
  time is swallowed.
- The Cosmos DB job-queue test names a container per test. It is not checked here, because the local emulator cannot
  run it.

## Acceptance criteria

- [x] The RavenDB and MongoDB job-queue tests drop every database they create, with a delete the server does not
      confirm retried, and a failure visible, not swallowed
- [x] Measured: a run leaves none behind, and with the cleanup disabled it does

## Outcome (2027-01-02)

**The fix.** Each affected test project gains a `LiveDatabases` helper, which hands out a test's database name,
remembers it, and drops every one when the test class is disposed. The RavenDB job-queue classes (`JobQueueLiveTests`,
`Task665RavenClaimLiveTests`) and the MongoDB `JobQueueLiveTests` take their names from it, the TASK-664 queue factories
included.
- The RavenDB delete waits up to 30 s for confirmation and retries twice (the server's confirmation timeout is what
  defeated `RavenLive`'s best-effort cleanup).
- A delete that still fails throws, so a leak is visible.

**Measured:**
- RavenDB: a run of the suite leaves 0 `birko_jobs_*` databases. With the cleanup disabled, the same run leaves 10.
- MongoDB: 357 before a run, 357 after (the 357 are earlier runs' leftovers).
- Both suites pass, 25 of 25 and 23 of 23, live.

**Cleaned up, with the user's approval:** 166 leftover test databases on the local RavenDB container, and the 10 the
proof left. **Not deleted:** the 357 old MongoDB databases, which the approval did not name.

**Not done:** `RavenLive`'s best-effort delete still swallows a failure, and the Cosmos DB job-queue test, which names a
container per test, is unchecked (the local emulator cannot run it). Both are outside this task's acceptance.

**Human test plan:** N/A — test hygiene, measured headlessly.

## Human test plan

N/A — test hygiene, measured headlessly.

Convention gate skipped: test-only change (a cleanup helper in two live test projects); no production code
