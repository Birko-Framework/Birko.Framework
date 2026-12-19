---
id: TASK-1075
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-08
depends-on: []
blocks: []
related: [TASK-827, TASK-1042, TASK-1072]
findings: []
pr: null
github-issue: null
jira-key: null
---

# RavenDB's atomic writes lose a concurrent update now and then in CI, and not on a developer machine

## Context

Measured 2026-12-08 in `live-tests.yml`'s RavenDB job (`ravendb/ravendb:latest`, digest
`sha256:01fb1a1720f6…`, the same digest as every earlier green run). Two different atomicity guarantees failed, each
intermittently:

| Run (commit) | Test | Result |
|---|---|---|
| 48051659410 (f5da9aa1) | `Birko.Data.RavenDB.Tests` `Task827PatchTests.Sync_parallel_increments_are_not_lost` | 54 of 80 increments |
| 48051659410 rerun (f5da9aa1) | the same | 79 of 80 |
| 48043795827 rerun (848e5cc8, green before) | the same | passed |
| 48043795827 rerun (848e5cc8) | `Birko.Security.Grants.Stores.Tests` `RavenDBGrantStoresTests.TwoUsersWithOneEmail_OnTwoInstances_OneGetsTheGrant` | no one skipped: both claims stuck |

The last green RavenDB jobs: 47866510232, 47884170945, 47888542081, 48003136236, 48043795827 (first run). The
commit that was green before fails now, so the push that first showed it (f5da9aa1) did not cause it.

Locally (Windows, `birko-live-raven`), the increment test passes 10 of 10 alone and the full suite 3 of 3 (525).

The two mechanisms are different: the increment is a server-side patch (`TryPatch`, `PatchCommandData`); the claim is
`UpdateIfAsync`'s compare-and-set. Both are documented as atomic on RavenDB (TASK-827, TASK-1042), and both are what a
consumer on RavenDB relies on to not lose a write. No hypothesis is adopted yet (rule 54).

## Acceptance criteria

- [ ] Reproduced, on a Linux runner or a Linux container against a Linux RavenDB, with the run count recorded. **Not met for the increments** (1 of 220 in CI, 0 locally and in 300 probe runs); met for the grant claim (deterministic offline, 2026-12-12).
- [x ] The cause named and measured; or the hypotheses tried and falsified recorded here.
- [x ] If a defect: fixed with a regression test that fails without the fix; if the fixture: the job made deterministic. (the grant claim was the fixture: a barrier, 1d0f1ebc)
- [x ] The RavenDB job is green on GitHub across several runs, linked here.

## Human test plan

N/A: the CI runs are the test.

## Investigation (2026-12-08): not reproduced; hypotheses falsified

Runs, all green (both tests: `Sync_parallel_increments_are_not_lost`, `RavenDBGrantStoresTests.TwoUsersWithOneEmail…`):

| Client | Server | Runs |
|---|---|---|
| Windows | RavenDB 6.0 (`birko-live-raven`) | increment 10/10 alone; full suite 3/3 (525) |
| Windows | RavenDB 7.2.8 (`ravendb/ravendb:latest` local, digest `180e51b9…`, CI's flags) | both 10/10 |
| Linux (`dotnet/sdk:10.0`, `--cpus=2`) | RavenDB 7.2.8 | both 10/10 |
| Linux (`--cpus=2`) | RavenDB 7.2.8 limited to 1 CPU | full suite 3/3 (525) and grants 3/3 |

Falsified:
- **The push**: the earlier green commit 848e5cc8 fails on a rerun too.
- **The server image changing**: CI pulled the same digest (`01fb1a17…`) for the green runs and the red ones.
- **The retry re-sending an applied write** (`RavenQueryRetry`): it retries only `IndexCreationException` and
  `DatabaseDisabledException`, both "nothing applied"; and a re-sent applied increment would over-count, not lose.
- **The compare-and-set itself**: `UpdateIfAsync` loads by id (never an index) and saves under optimistic concurrency with
  the change vector, retrying the condition on `ConcurrencyException`. Sound as written.
- **An ambient session leaking from a parallel test** (which would send the sync increment down the non-atomic
  read-modify-save path): `AmbientSession` is per flow, cells are installed only inside a unit of work or a write
  boundary, a unit of work publishes the async session type, and every test store has its own database
  (`birko-task555-{guid}`), so no key can collide.

Not yet tried: the CI server digest locally (`01fb1a17…` differs from the local `latest`, `180e51b9…`; needs a pull);
the server's own log at the moment of a failure (CI prints none today).

## Next: diagnostics in CI (the user's decision, 2026-12-08)

`live-tests.yml`'s RavenDB job gains two steps: one always prints the server build and runs each of the two tests 10
times, reporting "N of 10 failed" as a notice without changing the job's result; one prints the server's own log
(`docker logs raven`, last 300 lines) when the job fails. The next runs give the failure rate on the runner and the
server's view of a failing write.

## First measurement (live-tests run 48082026066, commit 5e9a169c)

The job passed. The server on the runner is **RavenDB 7.2.10** (build 72070, commit 266f2aa); the local `latest` used in
the investigation was 7.2.8, and `birko-live-raven` is 6.0. Increments: 0 of 10 failed. The grant claim failed on its
first repetition, and the measurement step stopped there: it ran under `bash -e`, so a failing `dotnet test` inside
`$(...)` ended the step instead of being counted (fixed: `|| true`). So the claim test fails often on the runner, and
the server version is now the leading difference, not yet a proven cause.

## Second measurement (live-tests run 48089031974, commit 5b3cc895)

Job green, RavenDB 7.2.10 again. Increments 0 of 10 failed; grant claim 0 of 10 failed. Over 2026-12-08: 3 failures in
the first CI runs (increments 54/80 and 79/80, one double claim), one more grant failure at the first measurement's
first repetition, then 0 in 30 repetitions on the runner. Intermittent and, today, rare; no cause established. The
measurement and the server-log-on-failure steps stay in live-tests, so the nightly runs keep counting and the next
failure brings the server's log.

## Third measurement (live-tests run 48117208686, commit c4d25efd)

Job green. Increments 0 of 10; grant claim **3 of 10** without a pass. None of the three printed an assertion
("Expected …") or a "Failed <test>" line, so they may not be the double claim at all: a run that crashed, timed out or
failed to start counts the same in that step. The step now prints the last 12 lines of every run without a pass, so the
next measurement says what the failures are before anything is concluded.

## Fourth measurement (live-tests run 48318276222, commit 81aac936)

Job green. Increments 0 of 10; grant claim 0 of 10, so the new tail printing had nothing to print. Over four
measurements: increments 0 of 40; grant claim 4 of 40 in the loop (one at run 1's first repetition, three in run 3 with
no assertion text). Waiting for a run whose tail shows what a failing grant claim reports.

## Fifth and sixth measurements (nightly live-tests 48589511688, 2026-12-10; 48835889730, 2026-12-11)

2026-12-10: increments 0 of 10; grant claim **1 of 10** (run 7). The tail shows a real test failure,
`TwoUsersWithOneEmail_OnTwoInstances_OneGetsTheGrant [FAIL]`, not a crash or timeout, but the minimal logger prints no
assertion message. 2026-12-11: 0 of 10 and 0 of 10. Totals: increments 0 of 60; grant claim 5 of 60.

The step now runs each repetition with `--logger "console;verbosity=normal"` and prints the failure's
`Error Message:` and stack. Normal verbosity drops the "Passed!" summary line (it prints "Test Run Successful."),
measured locally, so the step now counts a pass by that line; keeping "Passed!" would have counted every run as failed.

## Seventh measurement (live-tests 48947556222, commit 1c6baa4a, 2026-12-12): the first assertion

Increments **1 of 10** failed, now with its message: `Expected store.Read(guid)!.Hits to be 80, but found 74
(difference of -6)` at `Task827PatchTests.Sync_parallel_increments_are_not_lost` (Task827PatchTests.cs:70). So the
increments failure is real lost writes, 6 of 80 parallel increments, not a crash or timeout. Grant claim 0 of 10.
Totals (CI loop): increments 1 of 70, grant claim 5 of 70. Next: read how the sync Increment reaches RavenDB (patch by
query or per document, and whether concurrent patches on one document can overwrite each other) before any change.

## Where a lost increment can come from (2026-12-12)

The sync `Update(filter, PropertyUpdate)` with an integer increment always takes `RavenDBStore.TryPatch`: it reads the
matching documents with the filter, then defers one server-side `PatchCommandData` per id and saves them in one
batch. A patch is applied atomically per document on the server, so two concurrent patches cannot overwrite each
other. The one silent drop is the read: when it finds nothing (`ids.Count == 0`), the update returns having done
nothing, and reads never wait for a stale index (only a save waits, `RavenIndexWait`).

Probes, local, Windows client, 20 runs of the test's pattern each (8 threads × 10 increments, each thread also doing
the filtered read and counting misses), plus 25 serial and 25×8 parallel first reads straight after a create (the
`Name` auto-index is created by that first query):

| Server | first reads missed | reads missed during patches | increments lost |
|---|---|---|---|
| RavenDB 6.0.110 (`birko-live-raven`) | 0/25, 0/200 | 0/1600 | 0 in 20 runs |
| RavenDB 7.2.8 (`ravendb/ravendb:latest`, local) | 0/25, 0/200 | 0/1600 | 0 in 20 runs |

So the read-side hypothesis is neither confirmed nor falsified: it does not happen here. CI runs 7.2.10 on a 2-core
Linux runner with a Linux client. `Task1075ConcurrencyProbeTests` (gated on `BIRKO_TASK1075_PROBE`, asserts nothing)
now runs once in the measurement step and reports both counts as a notice: misses alongside losses would put the cause
in the read, losses with no misses in the patch.

## Eighth measurement (live-tests 48950231736, commit d63f56f5, 2026-12-12): the grant claim's assertion, and the first probe

Increments 0 of 10. Grant claim **3 of 10**, each with the same message:
`Expected results.SelectMany(r => r.Skipped) to contain a single item, but the collection is empty`. No claim was
skipped. (Corrected below: this is not a double claim.) The probe (Task1075ConcurrencyProbeTests) on the runner: filtered reads
that missed the document 0 of 1600, runs with lost increments 0 of 20.

Totals (CI loop): increments 1 of 80, grant claim 8 of 80. Both are lost-update shapes (two writers read the same state
and both write); next is reading how the grant claim decides that an invitation is still unclaimed on RavenDB and what
makes the second claim fail on the other backends.

## The grant claim failure is the test's timing, not a double claim (2026-12-12)

**Correction of the eighth measurement's reading.** FluentAssertions stops at the first failing assertion, and the
failing one is the test's second: the first, `results.Sum(r => r.Redeemed.Count).Should().Be(1)`, passed. So one sign-in
redeemed the invitation and the other neither redeemed it nor was refused: nobody got the grant twice.

Mechanism. `GrantSignInService.OnSignInAsync` lists the pending invitations for the email (a query that excludes
redeemed ones), then redeems each with a conditional write. The test slows the redeem's read-by-Guid (50 ms) so both
sign-ins read before either writes, but nothing makes the two *listings* happen together. When the second listing
runs after the first sign-in has redeemed (a slow RavenDB query on the second instance, in CI), the invitation is no
longer pending: that sign-in finds nothing, which is correct behaviour (the same as two sign-ins one after the other),
and the test's `Skipped.ContainSingle()` fails.

Reproduced offline and deterministically: with only the second listing slowed (300 ms) and no barrier, the test fails
on InMemory and SQLite with exactly CI's message. Fix (test only): both instances' listings meet at a barrier before
either redeems, so the race the test is about always happens; the 300 ms slow listing stays in the test as the proof.
Passes 5 of 5 on InMemory and SQLite, 5 of 5 live on RavenDB 6.0.110; the grant-stores suite passes (69 offline,
7 RavenDB live).

What remains of TASK-1075: the lost increments (1 of 80 in CI; the probe saw 0 of 1600 missed reads and 0 lost
increments on the runner). The grant claim stays in the measurement step, which should now report 0.


## Ninth to eleventh measurements (live-tests 48986419844 push, 48996601395 and 49126702450 nightly; commit 1d0f1ebc, 2026-12-12 and 13)

All three: increments 0 of 10, grant claim **0 of 10** (it failed 8 of 80 before the barrier fix), probe 0 of 1600 reads
missed and 0 of 20 runs losing an increment. The grant claim is fixed on the runner as well. Totals for the lost
increments: 1 of 110 repetitions, plus 0 of 60 probe runs, since measurement began; still unreproduced.

## Twelfth to twenty-second measurements (2026-12-14 to 2026-12-19)

Eleven live-tests runs, all green: nightly 49337375061, 49646142680, 49802621864, 50005184905, 50249134577,
50458773242; push 49488493547, 49513400853, 50270119978, 50322214827, 50460500430. Each: increments 0 of 10, grant
claim 0 of 10, probe 0 of 1600 reads missed and 0 of 20 runs losing an increment.

Totals since measuring began: lost increments **1 of 220** repetitions and 0 of 300 probe runs (24,000 filtered reads, none missed); grant claim 0 of 140
since the barrier fix (8 of 80 before it).

## Outcome (2026-12-19, the user's decision: close, keep watching)

- **Grant claim: fixed.** It was the test's timing, not a double claim: the second sign-in could list after the first
  had redeemed and correctly find nothing. Both listings now meet at a barrier (1d0f1ebc); reproduced offline before the
  fix, 0 of 140 in CI after it.
- **Lost increments: not reproduced, cause unknown** (rule 54: no hypothesis adopted). One run of 220 lost 6 of 80
  parallel increments (2026-12-12). The falsified hypotheses are recorded above; the read-side one (a filtered read
  that finds nothing) was never seen, 0 of 24,000 probe reads on the runner.
- **Still watching:** the measurement and probe steps stay in `live-tests.yml` with the server log on failure, so a
  future loss arrives with its assertion message, the probe's read-miss count and RavenDB's log. File a new task then,
  linking this one.
