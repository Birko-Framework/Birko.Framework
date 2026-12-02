---
id: TASK-1043
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P3
assignee: agent
created: 2026-12-02
depends-on: []
blocks: []
related: [TASK-1032]
findings: []
pr: null
github-issue: null
jira-key: null
---

# The EventBus outbox on any backend, over IStoreFactory, with its transaction limits stated

## Context

The user's decision (2026-12-02), from the store-factory survey at [[TASK-1032]]. `Birko.EventBus.Outbox.SQL` (390
lines) uses only generic store calls (`CreateAsync`, `ReadAsync`, `UpdateAsync`, `DeleteAsync` on an
`AsyncDataBaseBulkStore`), so a factory-backed outbox would run on every backend.

**The caveat that makes this more than a port:** an outbox is only correct when the message is written in the same
transaction as the business change (rule 6: a boundary is only as wide as its narrowest participant). On SQL that holds
through the ambient boundary; on a backend without multi-document transactions, or when the outbox lives in another
database, it does not, and the outbox degrades to "at least once, possibly orphaned". That must be stated, and refused
or reported where it cannot hold, not silently offered.

Consumer (measured 2026-12-02): Symbio uses the SQL outbox (`Symbio.Infrastructure/Messaging/DurableOutboxExtensions.cs`,
`Symbio.Tests.Unit/DurableOutboxTests.cs`). Its table and behaviour must keep working.

## Acceptance criteria

- [x] A factory-backed outbox store, registered from an `IStoreFactory`
- [x] For each backend, whether the outbox write can share the business write's transaction is measured and written
      down; where it cannot, the registration says so (refuses, or requires an explicit opt-in), per rule 55
- [x] The outbox tests bound to it on SQLite offline and the live backends, green with `BIRKO_REQUIRE_LIVE=1`, including
      a rollback test: a rolled-back business write leaves no message, on every backend that claims it
- [x] Symbio's existing SQL outbox table reads back unchanged, or the migration is written down; Symbio told;
      `CLAUDE.md` § Recent Updates notes it

## Out of scope

- The dispatcher and retry policy.

## Human test plan

N/A — fully covered by automated tests (live, every backend). The one Symbio-visible path is Symbio's own migration
to `AddOutbox(factory)`, which the Symbio session makes and tests in Symbio (the user's decision).

## Implementation plan

Decided 2026-12-02 with the user:
1. Replace Birko.EventBus.Outbox.SQL. The Symbio session migrates Symbio's `DurableOutboxExtensions`; Symbio does not
   build against the framework until it does.
2. A backend where the outbox write cannot share the business write's transaction needs an explicit
   `allowNonTransactional: true` (rule 55). A backend without a compare-and-set is refused outright.

Shape as TASK-1042: a new project, Birko.EventBus.Outbox.Stores, so the core gains no Data dependency. The claims and
marks go through `UpdateIfAsync` with the SQL store's conditions. The transactional set is measured, not assumed, by a
rollback test per backend. A legacy table is dumped from the old store before it is deleted.

## Outcome (2026-12-02)

- **New Birko.EventBus.Outbox.Stores:**
  - `FactoryOutboxStore`: claim, reclaim, abandon and both marks are each one compare-and-set, through a protected
    virtual `UpdateIfAsync` seam. `claimTimeout` and `maxAttempts` keep the SQL store's defaults.
  - `OutboxStoreBackends`: `Require(factory, allowNonTransactional)` and the measured `Transactional` set.
  - `OutboxEntryModel`: BCL `[Table("__Outbox")]`, the old table's columns (`HeadersJson` became `Headers`, the old
    column name).
  - `AddOutbox(services, factory, configure, allowNonTransactional)`.
- **Measured, per backend** (rollback test: a business row and an outbox entry in one unit of work):
  - Both gone after a rollback and both kept after a commit: SQLite, PostgreSQL, MySQL, SQL Server (`SqlUnitOfWork`),
    MongoDB on the replica set (`MongoDbUnitOfWork`), RavenDB (`RavenDbUnitOfWork`). These need no opt-in.
  - Elasticsearch: the entry survived the rollback. Cosmos DB: its stores read no ambient session, and its batch is
    single-partition and explicit (read from the code; the test records it has no unit of work to join). InMemory: no
    unit of work. These need `allowNonTransactional`.
  - JSON, XML: no compare-and-set, refused even with the opt-in.
- **Tests:** `Birko.EventBus.Outbox.Stores.Tests`, 168, on InMemory and SQLite offline and the seven live backends,
  4 of 4 live runs green under `BIRKO_REQUIRE_LIVE=1`. The old suite's DI tests for the core `AddOutbox(Func<…>)`
  overload moved to Birko.EventBus.Outbox.Tests over the in-memory store (20 pass there).
- **Legacy:**
  - `Fixtures/LegacySqLiteOutboxDatabase.sql` was dumped from the old store (pending, held, published and failed
    entries; claim and publish times pinned to fixed dates). It reads, claims, cleans up and takes new entries.
  - On PostgreSQL, SQL Server and MySQL, a throwaway check run before the deletion had the old store write and the new
    one read and mark, and the reverse. All three passed. Symbio's tables read as they are; no migration of data.
- **Removed:** Birko.EventBus.Outbox.SQL and its tests.
- **Updated:** `.slnx` and workspace (renamed in place), Sandbox aggregator, spec map, README, CLAUDE-projects (catalog
  and graph), CLAUDE-maintenance, docs/dependencies.md, docs/event-bus.md (backend table), the Outbox README, and the
  comments that named `SqlOutboxStore`.
- **Checks:** solution build, Birko.Sandbox 20 verified, spec-links `--check` agrees.
- **Symbio:** told, with the migration (below). Until it lands, Symbio.Birko does not build against the framework.
  - Replace `Birko.EventBus.Outbox.SQL` with `Birko.EventBus.Outbox.Stores` in Symbio.Birko.csproj.
  - In `DurableOutboxExtensions.Build`, return `new FactoryOutboxStore(new PostgreSQLSqlStoreFactory(settings))`,
    `MSSqlSqlStoreFactory` and `SqLiteSqlStoreFactory` likewise, or register through `services.AddOutbox(factory, configure)`.
  - The `__Outbox` table is unchanged.
