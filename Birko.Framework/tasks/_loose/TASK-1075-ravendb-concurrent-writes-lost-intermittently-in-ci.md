---
id: TASK-1075
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: todo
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

- [ ] Reproduced, on a Linux runner or a Linux container against a Linux RavenDB, with the run count recorded.
- [ ] The cause named and measured; or the hypotheses tried and falsified recorded here.
- [ ] If a defect: fixed with a regression test that fails without the fix; if the fixture: the job made deterministic.
- [ ] The RavenDB job is green on GitHub across several runs, linked here.

## Human test plan

N/A: the CI runs are the test.
