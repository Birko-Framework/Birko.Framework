---
id: TASK-914
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
# blocked: <reason> — set by /tasks block, never by hand; status stays as it is; /tasks unblock removes it
priority: P3
# assignee — one of: agent (default), unassigned, human, or an installed agent type's name; ai is read as agent, never written
assignee: agent
created: 2026-11-11
depends-on: [TASK-908]
blocks: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# InfluxDB: a timeout looks like the caller's cancellation and is never retried

## Context

Found by TASK-908 (2026-11-11), measured chain `TaskCanceledException` → `IOException` → `SocketException 995`:
- A client timeout surfaces as an unwrapped `OperationCanceledException` (the store's
  `catch ... when (ex is not OperationCanceledException)` lets it through), so a caller cannot tell a timeout from its
  own cancellation (rule 9: the exception type is a contract).
- `Settings.IsTransientException` looks for `TaskCanceledException` with an inner `TimeoutException`, which the real
  chain never has, so a timeout is never retried even with a `RetryPolicy` (check rule 66: a read may retry, a write
  only when nothing was applied).
- `Settings.LoadFrom` does not copy `RetryPolicy`.

## Acceptance criteria

- [x] Reproduce each (rule 54).
- [x] A timeout is distinguishable from caller cancellation; transient classification matches the real chain; `LoadFrom`
      copies `RetryPolicy`. Tests red before.

## Out of scope

- The timeout setting (TASK-908, done).

## Outcome (2026-12-27)

All three reproduced live on InfluxDB 2 (rule 54), then fixed:

1. **A timeout read as a cancellation.** Measured chains: a timed-out query throws `TaskCanceledException` →
   `IOException` → `SocketException 995`; a timed-out bucket call an `HttpException` (status 0) around the same. No
   `TimeoutException` anywhere, so the store's `catch … when (ex is not OperationCanceledException)` let the query timeout
   out as a bare cancellation. `Settings.AsTimeout(ex, ct)`: a cancellation in the chain while the caller's token is not
   cancelled is the client's timeout. Both retry wrappers (async and sync) rethrow it as a `TimeoutException` naming
   `RequestTimeout`, which the store wraps in its `InvalidOperationException` like any failure; a caller's cancellation
   stays an `OperationCanceledException`.
2. **A timeout was never retried.** `IsTransientException` looked for a `TimeoutException` inside the
   `TaskCanceledException`, which the real chain never has. The converted `TimeoutException` is transient, so a
   `RetryPolicy` now retries it; the first-use bucket check goes through the same wrapper (re-running it finds a bucket a
   timed-out create made). **Rule 66 checked:** a retried write is safe here, since the point (and its timestamp) is built
   once outside the retry, so it is re-sent identically and overwrites itself; a delete is idempotent.
3. **`LoadFrom` dropped `RetryPolicy`.** Copied now, through both overloads.

**Tests:** `Task914TimeoutAndRetryTests`: all three failed on the old code (a `TaskCanceledException` where the
`InvalidOperationException` was expected; an `HttpException` where the `TimeoutException` was expected; `RetryPolicy` not
copied). The retry count is a range (2 to 4): the bucket check may time out and recover on a retry before the read spends
its own two (measured 2 or 3 across runs). **Inverted (rule 56):** TASK-908's two live tests pinned the timeout as
`OperationCanceledException`; they now expect the `TimeoutException`.

InfluxDB suite 92/92 live, the 100k-point heavy case included. **Breaking (small):** code catching
`OperationCanceledException` to detect an InfluxDB timeout must catch the `InvalidOperationException` with an inner
`TimeoutException`. Specs respecced: backend-store-implementations, settings-configuration-chain.

## Human test plan

N/A — fully covered by automated tests.

## Implementation plan
