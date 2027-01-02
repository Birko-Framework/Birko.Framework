---
id: TASK-1189
parent: null
status: done
priority: P2
assignee: ai
created: 2027-01-02
depends-on: []
blocks: []
related: [TASK-143]
findings: []
pr: null
github-issue: null
jira-key: null
---

# Stores: a SaveCore seam, so the upsert's miss-to-create is done once

## Context

The user's decision at [[TASK-143]] (2027-01-02): stores override protected `*Core` methods for the jobs the base
class does once, converted step by step. Four stores override `SaveAsync` (Cosmos DB, InfluxDB, MongoDB, RavenDB) and each re-implements the upsert; InfluxDB's lacked the catch that turns an update miss into a create until TASK-1183 added it. The base does that once, and the stores keep their native save.

## Acceptance criteria

- [x] A protected seam in the abstract bases, reached through a non-virtual public wrapper that does the shared job once
      (rule 12's shape)
- [x] Every listed override moves to the seam; its copy of the shared job is deleted, not left as dead defence
- [x] Each affected backend's suite passes unchanged, live where it has live tests, and the shared job is proven red on
      one converted store with the wrapper's job removed
- [x] The converted entries leave `Task143PublicCrudOverrideTests`' allowlist

## Outcome (2027-01-02)

**The seam.** `AbstractAsyncStore.SaveAsync` (and the sync `Save`) now runs the lazy-init gate once, first, and then the
new protected `SaveCoreAsync` / `SaveCore`. Its default is `StoreSave`, the existing create-or-update-on-miss decision.
- The three native upserts move onto the seam and drop their own gate calls, with the comments recording each slip:
  MongoDB (`ReplaceOne` with `IsUpsert`), Cosmos DB (`UpsertItemAsync`) and RavenDB (`StoreAsync`).
- InfluxDB's `SaveAsync` override is deleted. It re-implemented `StoreSave`'s decision, the catch from TASK-1183 included,
  and the base now does that.
- The four `SaveAsync` entries leave `Task143PublicCrudOverrideTests`' allowlist, so a new public save override now
  fails that test.

**Caught by the regression run and fixed before closing.** My first version checked for a null entity before the gate,
so an unconfigured store answered `Guid.Empty` to `SaveAsync(null)` instead of refusing. Cosmos DB's
`SaveAsync_WithNullData_IsRefused` (TASK-812's rule) went red. The gate now runs first, as all three native stores did.
On the other backends this is the one behaviour change: an unconfigured store refuses a null save instead of answering
empty.

**Proof.** With the gate removed from the base `SaveAsync`, the converted stores fail: Cosmos DB 1, MongoDB 1 and RavenDB 4
(the unconfigured-store contract and the null-save test).

**Regression:**

| Suite | Passed |
|---|---|
| `Birko.Data.Tests` | 344 |
| InMemory | 574 |
| JSON | 566 |
| XML | 644 |
| Patterns | 174 |
| Repositories | 28 |
| Tenant | 126 |
| Cosmos DB | 728 |
| MongoDB (live) | 669 |
| RavenDB (live) | 599 |
| InfluxDB (live) | 149 |

The whole solution builds. RavenDB's first full run lost 2 tests, and a rerun passed all 599; its slowness locally (12
min) is 96 leftover test databases on the local container.

**Human test plan:** N/A — headless, covered by the backend suites.

## Human test plan

N/A — headless, covered by the backend suites.

Convention gate: clean; breaking-change rule does not apply (public signatures unchanged, a protected virtual added) (generic + verify-birko-conventions)
