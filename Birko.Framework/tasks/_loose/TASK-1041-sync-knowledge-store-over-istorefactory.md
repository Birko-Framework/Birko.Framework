---
id: TASK-1041
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P3
assignee: agent
created: 2026-12-02
depends-on: []
blocks: []
related: [TASK-1032, TASK-1013]
findings: []
pr: null
github-issue: null
jira-key: null
---

# One sync knowledge store over IStoreFactory, replacing the seven per-backend packages

## Context

The user's decision (2026-12-02), from the store-factory survey at [[TASK-1032]]. `Birko.Data.Sync.{Sql, MongoDb,
RavenDB, Json, Xml, CosmosDB, ElasticSearch}` each carry their own `*SyncKnowledgeItem : AbstractModel,
ISyncKnowledgeItem` and a thin subclass of that backend's store implementing the knowledge-store interface (124–233
lines each). This is the shape TASK-1013 collapsed for OAuth and TASK-1032 collapses for Workflow: one model, one store
over `IStoreFactory`, which also brings SQLite and any future backend.

Measured 2026-12-02: no consumer in `Birko/Consumers` references a `Birko.Data.Sync.<backend>` package or a
`*SyncKnowledgeStore` type (Birko.Sandbox imports the projitems only through the framework aggregator).
`Birko.Data.Sync.Tenant` is a decorator, not a backend, and stays.

## Acceptance criteria

- [x] A factory-backed sync knowledge store (async only, the user's decision 2026-12-02; the sync side has no factory), with one `[Table]`-attributed model
      that carries what each backend needs
- [x] The existing sync contract tests (or a new shared contract) bound to it on InMemory and SQLite offline and every
      live backend, green with `BIRKO_REQUIRE_LIVE=1`
- [x] The seven packages, their tests, and their `.slnx` / workspace / aggregator registrations and docs removed;
      `CLAUDE.md` § Recent Updates notes it (breaking for anyone outside the measured consumers)
- [x] Data written by a per-backend store reads back through the factory store (same table / collection and field
      names), or the migration is written down

## Out of scope

- `Birko.Data.Sync.Tenant` and the sync algorithm itself.

## Human test plan

N/A — fully covered by automated tests.

## Implementation plan

Decided 2026-12-02 at pick (the user): **async only**. The store factory hands out async stores only, the knowledge
logic is generic, and no active consumer uses the sync store API. Measured: Symbio has 373 async store usages and 0
sync, DraCode 4 and 0, BardStudio 2 and 0; only Affiliate, its Symbio.Modules copy and WorkoutTracker use sync stores,
and none of them uses Sync. The user recalled an earlier discussion about sync stores; none was found in the
framework's or the consumers' tasks, features and ADRs, or in memory. The plan: one model and one store in
Birko.Data.Sync, forwarding the bulk-store surface, as Birko's decorators do. Then capture a legacy SQL table, bind the
knowledge and engine cases on every backend, remove the packages, and regenerate the spec.

## Outcome (2026-12-02)

- **Birko.Data.Sync:**
  - `Models/SyncKnowledgeItem`: BCL `[Table("SyncKnowledge")]` and `[Key]`, `[MaxLength(100)]` on Scope and the two
    versions, `[Required]` as before. These are the old SQL table and columns, without its auto-increment `Id`.
  - `Stores/AsyncSyncKnowledgeStore`: built from `IStoreFactory` or any `IAsyncBulkStore<SyncKnowledgeItem>`. It
    provides the knowledge operations (the old logic: last sync time derived from rows, stamping a scope in one bulk
    write, `CreateKnowledgeItem`), forwards every store operation, and refreshes an `IAsyncRefreshableStore` after each
    write. It also implements `IStoreWrapper`.
- **Tests:** `Birko.Data.Sync.StoreFactory.Tests`, 80.
  - Covered: the knowledge cases the seven suites pinned, plus two engine cases (a second run updates its row; a scope
    whose first run wrote nothing is not initial afterwards).
  - Run on InMemory, SQLite, JSON and XML offline, and live on PostgreSQL, MySQL, SQL Server, MongoDB, Elasticsearch,
    RavenDB and Cosmos DB: 80/80. The first offline run had 6 failures from a missing `Ready()` guard in one test, a
    test bug.
  - Found live, filed: MongoDB stored a wall-clock 10:00 as 09:00Z on this UTC+1 machine. That is a store-wide
    defect, [[TASK-1045]]. The engine and `CreateKnowledgeItem` stamp `DateTime.UtcNow`, so the contract uses UTC
    stamps.
- **Legacy SQL:** `Fixtures/LegacySqLiteSyncKnowledgeDatabase.sql`, dumped from the old SQL package before deletion.
  It reads and stamps as is. A new row fails until its `Id` column (`NOT NULL`, no default, unmapped) is dropped, which
  the test proves both ways, and the migration is written in Birko.Data.Sync's CLAUDE.md and docs/sync.md.
- **Removed:** the seven packages and their seven test projects, 78 files.
- **Updated:** `.slnx`, workspace, Sandbox aggregator, `live-tests.yml` (the suite runs per job, filtered to its
  servers), README, CLAUDE-projects, docs (sync, dependencies), Birko.Data.Sync's CLAUDE.md and README, the spec map,
  and an annotation in the rulebook (a historical measurement names a deleted class).
- **Spec:** `/specs regen data-sync`, a scoped harvest. 2 requirements changed, 2 removed and 2 added, and the Purpose
  paragraph rewritten.
  - The user confirmed the changes were intended and accepted the spec.
  - The evidence pass was not re-run: the stamps are carried from before, which the frontmatter says.
- **Regression:** Sync 98, Sync.Tenant 41. Birko.Sandbox 20 verified. Symbio.Birko builds. The spec-links check passes.
- Symbio's own `docs/93-birko-mapping.md` names the old packages, so Symbio was told.
