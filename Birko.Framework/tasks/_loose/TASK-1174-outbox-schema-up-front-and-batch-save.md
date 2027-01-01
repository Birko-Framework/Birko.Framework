---
id: TASK-1174
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
# blocked: <reason> — set by /tasks block, never by hand; status stays as it is; /tasks unblock removes it
priority: P3
# assignee — one of: agent (default), unassigned, human, or an installed agent type's name; ai is read as agent, never written
assignee: agent
created: 2027-01-01
# depends-on: task or story ids this task waits for — see the tasks skill's slicing.md § Where the edges live
depends-on: []
blocks: []
# findings: ids this task remediates — from a review/audit/harvest/drill pass, or from ordinary
# field use with no pass behind it at all. Prefixes: see /tasks intake
findings: []
pr: null
github-issue: null
jira-key: null
---

# Outbox store: make sure of the table up front, and save many entries in one statement

> Filed with nobody to answer — inferred, not chosen: title, parent, priority, assignee.

## Context

Asked by the FinStat session (its TASK-008, announcing changed companies), filed by the user's choice (2027-01-01).

FinStat writes one outbox message per changed company, inside the unit of work that applies a batch of up to 500
source records. It uses `OutboxEventBus` over `FactoryOutboxStore` over `PostgreSQLSqlStoreFactory`, and the writes
join the `SqlUnitOfWork` (tested live there). Two costs showed up, both read from the code and not a defect:

1. **The schema check repeats before every message.** `AbstractAsyncStore.EnsureInitializedAsync` skips the check only
   when `_initialized && CanTrustRememberedInitialization`. A SQL store does not remember an initialisation that ran
   inside a caller's transaction (rule 7: a participating schema-ensure is not remembered). FinStat's writes always run
   inside the batch's transaction, so every `SaveAsync` checks the table again: two round trips per message, not one.
   The store would remember an initialisation done outside a transaction, but a consumer cannot ask for one:
   `FactoryOutboxStore` keeps its store private, `IOutboxStore` has no such member, and
   `SqlStoreFactory.GetAsyncStore<T>()` returns a new store on each call, so initialising a store taken from the
   factory does not initialise the outbox's own. The only way today is a side effect (a `CleanupAsync` that deletes
   nothing).

2. **One statement per message.** `IOutboxStore.SaveAsync` takes one entry and `OutboxEventBus.PublishAsync` calls it
   once per event. `FactoryOutboxStore` already holds an `IAsyncBulkStore<OutboxEntryModel>`, so a batch of entries
   could be one bulk create.

Measured at FinStat: a round trip to PostgreSQL is about 1.8 ms from the host and 0.28 ms from a container beside the
database. A daily file of a few thousand companies therefore costs seconds, so this is not urgent. The user chose the
framework change over a workaround in FinStat, and over FinStat writing into the outbox table with its own SQL.

## Acceptance criteria

- [x] A consumer can ask the outbox store to make sure of its schema before any transaction is open, through a public
      member. After that call, a `SaveAsync` inside a `SqlUnitOfWork` runs no schema check (measured on PostgreSQL:
      statements per save, before and after).
- [x] The rule 7 promise still holds: an initialisation that ran inside a caller's transaction is still not
      remembered, and a table created inside a rolled-back transaction is not treated as present.
- [x] A consumer can save several outbox entries in one call, on the store and through the event bus, and inside a
      `SqlUnitOfWork` they are written in one statement (or the provider's bulk form) and roll back together.
- [x] Saving an empty batch writes nothing and does not fail; a null batch or a null entry in it is refused by name.
- [x] `InMemoryOutboxStore` and every other `IOutboxStore` in the framework implement the new members, or the members
      are added in a way that does not break a consumer's own `IOutboxStore` without saying so (decide and record it).
- [x] Tests: live on PostgreSQL for the two SQL behaviours, each red when its change is reverted; the in-memory store
      covered. README and CLAUDE.md of `Birko.EventBus.Outbox` and `Birko.EventBus.Outbox.Stores` updated.

## Out of scope

- Changing when a SQL store may remember its initialisation (rule 7 stays as it is).
- The outbox processor's read side (claiming and publishing batches).
- An index on the outbox table's status column.

## Outcome (2027-01-01)

**Schema up front.** `IOutboxStore.EnsureSchemaAsync` is a default interface member that does nothing.
`FactoryOutboxStore` overrides it with the inner store's `InitAsync`. Called outside any transaction, the store
remembers it, so a `SaveAsync` inside a `SqlUnitOfWork` sends only its insert. Measured on PostgreSQL: two saves send two
statements naming the outbox table, where without it each save adds a schema check. Rule 7 is unchanged: an
`EnsureSchemaAsync` run inside a unit of work is not remembered, and the next save still checks the table (pinned).

**A batch in one call.**
- `IOutboxStore.SaveManyAsync` is a default member: it checks the batch with `OutboxBatch.Require` (null batch refused,
  null entry refused naming its position, empty writes nothing), then calls `SaveAsync` per entry.
- `FactoryOutboxStore` overrides it with one bulk `CreateAsync`, which joins the unit of work and rolls back with it. On
  PostgreSQL that is one statement; on SQLite, the provider's bulk form, a prepared insert per row in one transaction.
- `InMemoryOutboxStore` checks the whole batch before adding any entry.
- `OutboxEventBus.PublishManyAsync` builds each entry as `PublishAsync` does (enrichers, clock, type), refuses a null
  event before writing, and writes them with one `SaveManyAsync`.

**Decision: default interface members**, recorded as the task asked. A consumer's own `IOutboxStore` keeps compiling,
and saves a batch one entry at a time until it overrides the member. This is covered by a test using a store written
before the change. The pattern is already established in the framework (`IDeduplicationStore`, `IBulkReadStore`,
`ICollectionBuilder`).

**Tests:**
- Contract suite, every backend: a batch writes every entry; empty, null and null-entry handling; a rolled-back batch
  writes nothing (transactional backends).
- SQL: `After_EnsureSchema_a_save_in_a_unit_of_work_runs_no_schema_check`,
  `EnsureSchema_inside_a_unit_of_work_is_not_remembered`, and `SaveMany_in_a_unit_of_work_is_one_statement`
  (PostgreSQL only, since SQLite's bulk form is per row).
- `Task1174OutboxBatchTests` (3 tests): a store written before the change; the in-memory store; `PublishManyAsync`.

**Proof, live on PostgreSQL:**
- *EnsureSchema a no-op*: the two schema tests fail.
- *SaveMany per entry*: the one-statement test fails.

Regression: Outbox.Stores 207 of 207 offline and PostgreSQL 24 of 24 live; Outbox 23 of 23; EventBus 150 of 150.

Docs: both projects' README and CLAUDE.md, and the `event-bus-and-messaging` spec ("The outbox saves a batch in one call
and can make sure of its schema up front").

**Human test plan:** N/A — headless, covered by automated and live tests.

## Human test plan

N/A — fully covered by automated tests (live database included).

## Implementation plan

_Populated by `/tasks plan TASK-1174` — leave empty until then._

Convention gate: full /verify-conventions + verify-birko-conventions run 2027-01-01; 1 finding (check 9, Recent Updates), resolved here after a CHANGELOG roll; 0 nullable warnings in the changed files
