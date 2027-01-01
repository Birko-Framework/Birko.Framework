---
id: TASK-1174
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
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

- [ ] A consumer can ask the outbox store to make sure of its schema before any transaction is open, through a public
      member. After that call, a `SaveAsync` inside a `SqlUnitOfWork` runs no schema check (measured on PostgreSQL:
      statements per save, before and after).
- [ ] The rule 7 promise still holds: an initialisation that ran inside a caller's transaction is still not
      remembered, and a table created inside a rolled-back transaction is not treated as present.
- [ ] A consumer can save several outbox entries in one call, on the store and through the event bus, and inside a
      `SqlUnitOfWork` they are written in one statement (or the provider's bulk form) and roll back together.
- [ ] Saving an empty batch writes nothing and does not fail; a null batch or a null entry in it is refused by name.
- [ ] `InMemoryOutboxStore` and every other `IOutboxStore` in the framework implement the new members, or the members
      are added in a way that does not break a consumer's own `IOutboxStore` without saying so (decide and record it).
- [ ] Tests: live on PostgreSQL for the two SQL behaviours, each red when its change is reverted; the in-memory store
      covered. README and CLAUDE.md of `Birko.EventBus.Outbox` and `Birko.EventBus.Outbox.Stores` updated.

## Out of scope

- Changing when a SQL store may remember its initialisation (rule 7 stays as it is).
- The outbox processor's read side (claiming and publishing batches).
- An index on the outbox table's status column.

## Human test plan

N/A — fully covered by automated tests (live database included).

## Implementation plan

_Populated by `/tasks plan TASK-1174` — leave empty until then._
