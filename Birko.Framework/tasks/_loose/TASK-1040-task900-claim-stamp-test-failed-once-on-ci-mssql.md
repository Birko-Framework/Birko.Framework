---
id: TASK-1040
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-02
depends-on: []
blocks: []
related: [TASK-900]
findings: []
pr: null
github-issue: null
jira-key: null
---

# TASK-900's claim-stamp test failed once on CI's SQL Server: a claim 453 ms older than its dequeue

## Context

The live-tests SQL job on `55d20fb0` (run 46743148453, 2026-12-01 21:04 UTC) failed one test:
`MSSqlTask900ClaimStampTests.TASK_900_a_claim_behind_a_slow_candidate_read_is_not_reclaimed_at_once`.

```
Expected claimed.LastAttemptAt to be on or after <2026-12-01 21:04:39.3288105> because the claim is stamped when it is
written, after the candidate read, but found <2026-12-01 21:04:39.175777>.
```

The test allows 300 ms (`ClaimTimeout`) between the claim stamp and `DequeueAsync` returning. Measured on CI: **453 ms**.
The test's slow candidate read is `ClaimTimeout + 150 ms` = **450 ms**, so the gap matches one slow read almost exactly.

- None of the commits in that push touch Birko.BackgroundJobs. The last eight live-test runs before it passed.
- Not reproduced: 8 of 8 runs passed against the local SQL Server (2026-12-02).
- `SqlJobQueue.DequeueAsync` stamps `LastAttemptAt` with `DateTime.UtcNow` in the claim's UPDATE, after the candidate read.
  After that, only the confirm read (`ReadAsync(j => j.Guid == claimId)`) runs before it returns.

Two hypotheses, neither adopted (rule 54):

1. **A real path where a slow read follows the stamp.** For example, the confirm read reaching the overridden bulk
   `ReadCoreAsync` on some route. Or a lost claim (token mismatch) followed by a second attempt whose candidate read is
   slow and that returns the first attempt's row. If so, the TASK-900 defect is still reachable there.
2. **A CI stall** (thread-pool starvation, a GC pause) of about 450 ms between the UPDATE and the return. The closeness to
   the read's delay would then be a coincidence.

## Acceptance criteria

- [ ] One hypothesis falsified by measurement, and the other confirmed or recorded with its evidence. Measure, for
      example, by logging the attempt count and each read's duration in the test's store on a failing run, or by stress
      runs in the Linux SDK container against the host's SQL Server, which matches CI's shape.
- [ ] If (1): the defect fixed, with a regression test that fails first.
- [x] If (2): the test's margin made robust in a way that still fails on TASK-900's original defect. Prove that by
      re-running it against a stamp taken before the read.

## Out of scope

- The same test on the other providers, unless the measurement implicates them.

## Human test plan

N/A — fully covered by automated tests.

## Implementation plan

Decided 2026-12-02 at pick: neither hypothesis reproduces locally, so make the test assert TASK-900's actual invariant
(stamp after the candidate read ended) instead of the proxy "within the claim timeout of the dequeue returning". The two
hypotheses then fail on different assertions, and the test writes its timeline, so a recurrence identifies itself.

## Outcome (2026-12-02)

- **Not reproduced, so neither hypothesis is falsified (rule 54: recorded).**
  - The test alone: 8 of 8 against the local SQL Server.
  - The whole BackgroundJobs.SQL suite live on all four providers, in parallel as CI runs it: 5 of 5 (68/68).
- Read of `DequeueAsync`: after the stamp's value is taken, the only step before the return is the claim UPDATE (and its
  confirm read). Waiting on a lock held by another class on the shared job table would make the stamp older by the wait.
  That is hypothesis (2) with a concrete mechanism. A wait that long in production, against a real claim timeout in
  minutes, is not a defect: the claim then really is that old.
- `Task900ClaimStampTests` reworked. Its first two criteria stay open on purpose: they wait for a recurrence.
  - The claim must be stamped on or after the moment the test store's candidate read **ended** (1 ms slack for
    DATETIME2 / DATETIME(6)). That is TASK-900's invariant, and it no longer depends on anything after the stamp.
  - `ClaimTimeout` is 1 s (was 300 ms), and the slow read is still 150 ms longer than it. A stall after the stamp no
    longer reclaims the job in the second dequeue.
  - The store writes each candidate read's and each claim UPDATE's start and end to the test output.
  - So on a recurrence, a failure of the first assertion is hypothesis (1), and a failure of the reclaim assertion only
    is (2) with its timing.
- Proven to still catch the original defect: with `SqlJobQueue` stamping `now` (taken before the read) again, all four
  providers failed (stamp about 1.2 s before the read ended). Then reverted; `SqlJobQueue.cs` is unchanged.
- Green: the four providers live, and the suite 3 of 3 runs (68/68).
- Not changed: the MongoDB twin (`JobQueueLiveTests` / `MongoDBJobQueueTests`) uses the same proxy. Out of scope until
  it fails.
