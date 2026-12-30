---
id: TASK-1167
parent: null
# status: todo | in-progress | verify | done | cancelled
status: todo
priority: P2
assignee: ai
created: 2026-12-30
depends-on: []
blocks: []
related: [TASK-827, TASK-828]
findings: [FIELD-CI-2026-12-30]
pr: null
github-issue: null
jira-key: null
---

# RavenDB: a filtered PropertyUpdate on a cold index patches nothing and reports success

## Context

Found in CI on 2026-12-30: the live-tests run for c26d5036 failed in the RavenDB job.
`Task827PatchTests.Sync_parallel_increments_are_not_lost` expected `Hits` 80 and found 79. Reproduced locally on the
RavenDB container: it failed on the first, cold run (1 m 24 s) and passed 5 runs after. The change under test (TASK-190)
does not reach this path.

**Mechanism.**
- `RavenDBStore.Update(filter, PropertyUpdate)` → `TryPatch` finds the documents with a query, `Read(filter, …)`, then
  patches each one by id.
- On a database where no index covers the filter yet, the first query creates RavenDB's automatic index and answers from
  it before it has caught up. It finds no document.
- `TryPatch` then returns `true` with nothing patched (`if (ids.Count == 0) return true;`), so the increment is lost
  silently (rule 22).
- TASK-828's index wait runs after a save and waits for existing indexes. It cannot cover an index the query itself
  creates.

The async path is the same. Every filtered patch, and the portable read-modify-save fallback, reads through the same
query.

## Measurement so far (2026-12-30) — the mechanism above is a hypothesis, not confirmed

Rule 54: a hypothesis that cannot be reproduced is recorded, not adopted.

**Failures seen.**
- 1 CI failure: `Sync_parallel_increments_are_not_lost`, 79 of 80.
- 1 local failure, on the first run against a just-started container (1 m 24 s). The local run's message was not captured,
  so which test failed there is not known.

**Not reproduced.**
- 5 warm local runs of `Task827PatchTests`.
- 3 cycles of `docker restart` followed by `Task827PatchTests`, without any change.
- A forced cold-index test (400 documents, then the first filtered `PropertyUpdate` and `Action` writes and a filtered
  delete on fields never queried), 3 runs without any change.

**A candidate fix was built and reverted** because nothing could show it working.
- A protected `ReadWriteTargets` / `ReadWriteTargetsAsync` hook on the abstract bulk bases, used by `Update(filter, Action)`,
  `UpdateAll(Action)`, `Delete(filter)`, `DeleteAll()` and RavenDB's `TryPatch`, defaulting to the ordinary read.
- RavenDB overrides it with a query customized by `WaitForNonStaleResults(RavenIndexWait.Timeout)`. The wait is on the
  write, as TASK-828 decided; reads are unchanged.

**Next step:** capture the failure. Make CI's RavenDB job keep the failing run's server log or the query's `IsStale`, or
loop the test on a fresh container until it fails with the stats printed. Only then fix.

## Second occurrence (2026-12-30, CI live-tests on `d059ebfe`)

Same test, same signature: `Expected store.Read(guid)!.Hits to be 80, but found 79` (Task827PatchTests.cs:70, 894 ms,
591 of 592 passed in the RavenDB job). The commit changed only migrations (TASK-178); nothing under Birko.Data.RavenDB was
touched, so this is the standing intermittent, not a regression. Two occurrences in about a day of CI runs (`c26d5036`,
`d059ebfe`), both one lost increment out of 80, both on GitHub's runner and never in the local cold-restart cycles. The job
was re-run. Still unreproduced locally; the hypothesis above stays a hypothesis (rule 54).

## Acceptance criteria

- [ ] A filtered write on RavenDB matches the documents a non-stale read would match: its matching query waits for
      non-stale results (or the auto index is ensured first), sync and async.
- [ ] A test that runs the filtered increment against a fresh database (no index yet) and finds every increment applied,
      red with the old query restored.
- [ ] `Task827PatchTests` stable over repeated cold runs.

## Human test plan

N/A — headless framework behaviour, fully covered by automated tests.
