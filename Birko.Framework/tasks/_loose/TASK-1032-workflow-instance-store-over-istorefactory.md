---
id: TASK-1032
parent: null
# status: todo | in-progress | verify | done | cancelled
status: done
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
- [x] A factory-backed `IWorkflowInstanceStore<TData>` exists, with one model carrying what the backends need (SQL
      table and column attributes; the Elasticsearch keyword mapping TASK-613 pinned)
- [x] TASK-446's contract is bound to it on InMemory and SQLite offline and on every live backend, all green with
      `BIRKO_REQUIRE_LIVE=1`
- [x] Under (b): the seven packages, their test projects, their `.slnx` / workspace / aggregator registrations and
      their docs are removed, and the change is noted in `CLAUDE.md` § Recent Updates
- [x] A table written by a per-backend store reads back through the factory store (same table and column names),
      or the migration step is written down

## Out of scope

- Changing `IWorkflowInstanceStore<TData>`'s contract.
- `SaveAsync`'s read-then-write upsert (see TASK-446's Out of scope).

## Human test plan

N/A — fully covered by the shared contract.

## Implementation plan

Drafted 2026-12-02 at pick, after the user's (b). A new shared project, Birko.Workflow.Stores, because Birko.Workflow is
documented dependency-free. It holds one backend-neutral model and one store over `factory.GetAsyncStore<T>()`,
mirroring TASK-1013's OAuth factory stores, with an Elasticsearch refresh after writes. TASK-446's contract is bound on
every backend. A legacy SQL table is captured from the old package before it is deleted. Then the packages and every
reference to them are removed, and the area's spec is regenerated.

## Outcome (2026-12-02)

- **Birko.Workflow.Stores:**
  - `FactoryWorkflowInstanceStore<TData>(IStoreFactory, ISerializer?)` with `InitAsync` / `DestroyAsync` / `Store`.
  - The ownership guard and the scoped finds are as before. An `IAsyncRefreshableStore` is refreshed after each write.
  - `Models/WorkflowInstanceModel`: BCL `[Table("__WorkflowInstances")]` and `[Key]`, plus `[UtcTimestamps]`.
- **The TASK-613 keyword mapping** was the deleted ES package's own explicit `[Keyword]` attribute. The neutral model
  has none, and the generic ES store's string matching is what the contract's finds exercise, live, green.
- **Tests:** `Birko.Workflow.Stores.Tests`, 112.
  - The contract on InMemory, SQLite, JSON and XML offline, and on PostgreSQL, MySQL, SQL Server, MongoDB,
    Elasticsearch, RavenDB and Cosmos DB live with `BIRKO_REQUIRE_LIVE=1`: all 110 green.
  - `LegacySqlWorkflowTableTests` (2) over `Fixtures/LegacySqLiteWorkflowDatabase.sql`, a database the old SQL package
    wrote (dumped before it was deleted). Its row loads, is found, and updates in place.
- **Removed:** the seven packages (78 files) and their seven test projects.
- **Every reference updated:** `.slnx`, workspace, Sandbox aggregator (Consumers repo), `live-tests.yml` (each job runs
  the new suite filtered to its servers), README, CLAUDE-projects (index and flow), CLAUDE-maintenance, docs (workflow,
  dependencies, configuration, serialization), the new-store-backend skill, Birko.Workflow/CLAUDE.md, the spec map.
  - Untouched on purpose: CODE-REVIEW-AUDIT-2026-06-17.md, a historical record.
- **`WorkflowInstanceOwnershipTests`' source scan** now expects one implementation and finds the root by
  Birko.Workflow.Stores. Workflow core suite 48/48.
- **Data the document-store packages wrote is not read** (their own collection, index and file names). No consumer had
  any: `IWorkflowInstanceStore` had 0 callers, measured at TASK-446 and again 2026-12-02. Written down in docs/workflow.md
  and the project's CLAUDE.md.
- **Spec:** `/specs regen workflow-state-machine`, a scoped harvest of the persistence requirements. 4 added, 3 removed
  and 9 changed, the rest verbatim, and the Purpose rewritten.
  - The user confirmed the changes were intended and accepted the spec.
  - Five statements are over 500 characters, three of them long already before (informational).
  - The evidence pass was not re-run: `shaped-by-derived` / `-unresolved` are carried from 2026-10-12, which a comment
    in the frontmatter says.
- **Checks:** Birko.Sandbox 20 verified, 0 failed. Symbio.Birko builds. The spec-links check passes.
