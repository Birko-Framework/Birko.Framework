---
id: TASK-1032
parent: null
# status: todo | in-progress | verify | done | cancelled
status: todo
priority: P3
assignee: agent
created: 2026-12-01
depends-on: []
blocks: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# One workflow instance store over IStoreFactory, instead of seven per-backend packages

## Context

Found at [[TASK-446]] (2026-12-01). The seven `Birko.Workflow.{SQL,JSON,XML,MongoDB,RavenDB,ElasticSearch,CosmosDB}`
stores are the same ~100 lines over seven store types, each with its own copy of the model. The copies have already
drifted: Raven calls `ReadFirstAsync` where the others call `ReadAsync`, Cosmos orders with `OrderBy.ByName` and
returns `existing.Guid ?? …`, and XML serializes the payload as XML (`DataXml`) where the rest use JSON. One gap
TASK-446 hit: `SqlWorkflowInstanceStore`'s settings constructor and `SqlWorkflowInstanceSchema` take `SqlSettings`,
which `SqLiteSettings` is not, so SQLite works only through the store constructor.

The user asked whether the store factory solves this. **Likely yes, with the TASK-1013 precedent:**
`AddOAuthServerStores(factory)` replaced the per-backend OAuth packages with one set of `[Table]`-attributed entities
over `IStoreFactory`. That runs on every backend, SQLite included: `StoreFactory.Create(ISettings)` takes the
backend's own settings, so the `SqlSettings` gap disappears. TASK-446's contract
(`tests/Shared/WorkflowInstanceStoreContract/`) is the safety net, since it binds to `IWorkflowInstanceStore<T>`
alone.

Measured at TASK-446: `IWorkflowInstanceStore` has 0 callers in the 16 consumer repos, so changing or removing the
packages breaks no consumer today.

**Open decision** (for the user, before planning):
- (a) Add `FactoryWorkflowInstanceStore<TData>(IStoreFactory)` beside the seven, or
- (b) replace the seven with it and delete the packages, as TASK-1013 did for OAuth.

## Decision (2026-12-02, the user): (b) replace

The user picked (b), after asking for a survey of where else the store factory fits (2026-12-02). The same
decision filed three siblings: [[TASK-1041]] (the seven Sync knowledge stores), [[TASK-1042]] (Grants on any backend)
and [[TASK-1043]] (the outbox on any backend). BackgroundJobs, EventSourcing, Migrations, Health.Data, Localization and
MessageQueue were surveyed and left alone: their per-backend code relies on native semantics (claims, atomic appends,
DDL, probes).

## Acceptance criteria

- [x] The open decision is recorded with the user's choice and date
- [ ] A factory-backed `IWorkflowInstanceStore<TData>` exists, with one model carrying what the backends need (SQL
      table and column attributes; the Elasticsearch keyword mapping TASK-613 pinned)
- [ ] TASK-446's contract is bound to it on InMemory and SQLite offline and on every live backend, all green with
      `BIRKO_REQUIRE_LIVE=1`
- [ ] Under (b): the seven packages, their test projects, their `.slnx` / workspace / aggregator registrations and
      their docs are removed, and the change is noted in `CLAUDE.md` § Recent Updates
- [ ] A table written by a per-backend store reads back through the factory store (same table and column names),
      or the migration step is written down

## Out of scope

- Changing `IWorkflowInstanceStore<TData>`'s contract.
- `SaveAsync`'s read-then-write upsert (see TASK-446's Out of scope).

## Human test plan

N/A — fully covered by the shared contract.

## Implementation plan

_Populated by `/tasks plan TASK-1032` — leave empty until then._
