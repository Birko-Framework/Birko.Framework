---
id: TASK-1040
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: todo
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
- [ ] If (2): the test's margin made robust in a way that still fails on TASK-900's original defect. Prove that by
      re-running it against a stamp taken before the read.

## Out of scope

- The same test on the other providers, unless the measurement implicates them.

## Human test plan

N/A — fully covered by automated tests.

## Implementation plan

_Populated by `/tasks plan TASK-1040` — leave empty until then._
