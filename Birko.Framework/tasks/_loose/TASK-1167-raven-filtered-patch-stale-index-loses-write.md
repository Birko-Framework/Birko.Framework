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

## Third measurement and a capture in place (2026-12-31)

**A sharper hypothesis.** The first query on a fresh database creates the auto index and RavenDB waits for it. Callers that
arrive *while* it builds find the index existing and stale, and do not wait. That would lose one or a few increments of a
parallel batch, which matches 79 of 80 better than a lost first query. It is still unconfirmed.

**Not reproduced**, all with `BIRKO_REQUIRE_LIVE=1` against the local RavenDB container:

| Probe | Fresh databases | Increments | Lost |
|---|---|---|---|
| 32 parallel single increments, straight after `Create` | 30 | 960 | 0 |
| The failing test's own shape (8 writers × 10), RavenDB at 0.5 CPU (`docker update --cpus 0.5`) | 20 | 1600 | 0 |
| The 32-writer probe again, at 0.5 CPU | 30 | 960 | 0 |

The probes were scratch tests and are not committed. Rule 54 holds: nothing is fixed on an unconfirmed mechanism.

**Capture.** `Task827PatchTests`' two parallel-increment tests now fail with `RavenLive.Diagnose()` as the reason: the
database, every index with `IsStale`, state and lock mode, and up to five indexing errors per index. Checked by forcing the
assertion. The forced failure read `index Auto/Counters/ByExact(Name) stale=False state=Normal lock=Unlock`.

The next CI occurrence will say whether the auto index was still stale, or errored, when the read came back short. That
answers the hypothesis either way. No product code changed.

**Next step:** wait for the next CI occurrence and read its message. Then fix (the candidate above), or look elsewhere if
the index was fresh.

## Note from TASK-1173 (2027-01-01)

The local RavenDB container these measurements used held 334 leftover test databases, and on it a new database was slow to
serve: a status poll timed out at 15 s, and `Task640RqlNameLiveTests` failed alone while passing 15 of 15 on a fresh
server. The one local failure recorded above ("the first, cold run") came from that container, so it may be this state
rather than the auto-index race. The CI occurrences are on fresh servers and stand as the evidence. Measure local repros
on a fresh container.

## Acceptance criteria

- [ ] A filtered write on RavenDB matches the documents a non-stale read would match: its matching query waits for
      non-stale results (or the auto index is ensured first), sync and async.
- [ ] A test that runs the filtered increment against a fresh database (no index yet) and finds every increment applied,
      red with the old query restored.
- [ ] `Task827PatchTests` stable over repeated cold runs.

## Human test plan

N/A — headless framework behaviour, fully covered by automated tests.

## Evidence 2027-01-01: a second CI failure, with the index NOT stale

Live-tests run 53177690832 (commit 9d0ac2de, which touched only InfluxDB): `Sync_parallel_increments_are_not_lost` expected
80 and **found 60**, i.e. 20 lost, not 1. The test's diagnostic reports the index as **`stale=False state=Normal`**, which
does not fit the cold-index mechanism above as the whole story. Recorded, not adopted (rule 54). Earlier failing runs checked
(53174425090, 53169727044, 52785875136) did not fail this test. The raw message:

> Expected store.Read(guid)!.Hits to be 80 because database birko-task555-ff3d2b144f184e8db8ee33cd9039ecb1: index Auto/Counters/ByExact(Name) stale=False state=Normal lock=Unlock; , but found 60 (difference of -20).


**Correction (same day, after reading the test):** both clues above are wrong.
- `birko-task555-` is the prefix every `RavenLive` database gets (`UpdateMissContractTests.cs:41`). Each one ends in a fresh
  GUID, so the test had its own database and no sibling shared it.
- `Diagnose()` runs after the 80 updates, so `stale=False` describes the index once it has caught up, not while the early
  queries ran.

The loss therefore fits the cold-index mechanism above: each `Update(filter, PropertyUpdate)` queries the auto-index
first, and the queries that arrive before it indexes the new document find nothing, patch nothing and report success.
20 lost rather than 1 is more of the parallel early queries landing in that window.
