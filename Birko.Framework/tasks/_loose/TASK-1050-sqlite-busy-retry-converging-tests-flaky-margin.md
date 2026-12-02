---
id: TASK-1050
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P3
assignee: agent
created: 2026-12-02
depends-on: []
blocks: []
related: [TASK-938, TASK-305]
findings: []
pr: null
github-issue: null
jira-key: null
---

# SQLite `BusyRetryTests`: the converging tests had a 400 ms margin and failed under load

## Context

CI's build-and-test failed at 7326bab2 on `BusyRetryTests.Async_bulk_insert_waits_out_a_lock_shorter_than_the_timeout_and_converges`
(1 of 3258). Reproduced locally in 1 of 15 runs of the class. Not caused by that push: the test's `BusyRow` has no
`DateTime`, and nothing in it touched SQLite writes.

Cause: the three converging tests hold the write lock for 600 ms against a 1 s busy timeout. The lock is released from a
`Task.Run` after a `Task.Delay`, so a loaded runner can push the release past 1 s. The insert then gets `SQLITE_BUSY`,
which TASK-938 deliberately does not retry.

## Acceptance criteria

- [x] The converging tests (async, sync, the connector's own bulk) wait inside a 5 s busy timeout. The tests whose lock
      must outlast the timeout (the control, both "one wait, not three") keep 1 s.
- [x] Repeated runs: 20 of 20 pass (1 failure in 15 before).

## Human test plan

N/A — test-only change.

## Outcome (2026-12-02, the user's "fix it now")

`NewSettings(int commandTimeout = 1)`, with a `ConvergeTimeout = 5` constant passed by the three converging tests.
Production code is unchanged.
