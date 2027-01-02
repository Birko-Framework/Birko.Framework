---
id: TASK-1190
parent: null
status: done
priority: P2
assignee: ai
created: 2027-01-02
depends-on: [TASK-1189]
blocks: []
related: [TASK-143]
findings: []
pr: null
github-issue: null
jira-key: null
---

# Stores: a ReadCore(Guid) seam, so a read by id cannot skip lazy-init

## Context

The user's decision at [[TASK-143]] (2027-01-02): stores override protected `*Core` methods for the jobs the base
class does once, converted step by step. Ten stores override `Read(Guid)` / `ReadAsync(Guid)` for a direct load by id (Cosmos DB, InfluxDB, InMemory, JSON, RavenDB, XML) and each must run lazy-init itself; TASK-720 found reads by id that skipped it. The base runs it once.

## Acceptance criteria

- [x] A protected seam in the abstract bases, reached through a non-virtual public wrapper that does the shared job once
      (rule 12's shape)
- [x] Every listed override moves to the seam; its copy of the shared job is deleted, not left as dead defence
- [x] Each affected backend's suite passes unchanged, live where it has live tests, and the shared job is proven red on
      one converted store with the wrapper's job removed
- [x] The converted entries leave `Task143PublicCrudOverrideTests`' allowlist

## Outcome (2027-01-02)

**The seam.** The public `Read(Guid)` / `ReadAsync(Guid)` now run the lazy-init gate once, then the new protected
`ReadCore(Guid)` / `ReadCoreAsync(Guid, ct)`. The default is the filter read over the shared `ModelByGuid` (CR-L205 keeps
sync and async identical). It is equivalent to before, when the public read by id went through the public filter read,
which gated.

The ten direct loads by id move onto the seam: Cosmos DB's point read (sync and async), InfluxDB's Flux read by id
(both), InMemory's dictionary lookup (both), JSON and XML's dictionary answer (sync), and RavenDB's load by document id
(both). Each drops its own gate call and the comment recording why it needed one (TASK-720, TASK-812, CR-H042, CR-H043,
CR-H077), replaced by one line saying the wrapper ran it. The ten leave `Task143PublicCrudOverrideTests`' allowlist.

**Proof.** With the gate removed from both base wrappers, four backends fail: InfluxDB 6, JSON 3, XML 7, Cosmos DB 4 (the
TASK-720 and TASK-812 first-read and unconfigured-store tests). InMemory still passes, because its setup does nothing: a
contract pin, not evidence.

**Regression:**

| Suite | Passed |
|---|---|
| `Birko.Data.Tests` | 344 |
| InMemory | 574 |
| JSON | 566 |
| XML | 644 |
| Cosmos DB | 728 |
| InfluxDB (live) | 149 |
| Tenant | 126 |
| Repositories | 28 |
| BackgroundJobs.RavenDB | 25 |
| RavenDB (live) | 599 |

The whole solution builds. The specs `backend-store-implementations` (the read-by-id requirement) and
`store-crud-contract` (its `SaveAsync` scenario, missed at TASK-1189) are updated.

**Human test plan:** N/A — headless, covered by the backend suites.

## Human test plan

N/A — headless, covered by the backend suites.

Convention gate: clean; 17 CS86xx in the touched store files pre-exist (no added line dereferences), TASK-456; breaking-change rule does not apply (generic + verify-birko-conventions)
