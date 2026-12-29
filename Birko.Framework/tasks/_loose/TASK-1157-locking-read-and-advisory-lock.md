---
id: TASK-1157
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
priority: P3
assignee: ai
created: 2026-12-27
depends-on: []
blocks: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# A locking read in key order, and an advisory lock, inside a unit of work

## Context

Asked by the FinStat session (its TASK-004, the apply step), filed by the user's choice (2026-12-27). FinStat uses a
table as a work queue. To take a batch it needs, inside one `SqlUnitOfWork`:

- a read that locks the rows it returns, filtered, ordered by key, limited, and continued after the last key taken
  (PostgreSQL: `SELECT ... WHERE ... AND key > @after ORDER BY key LIMIT n FOR UPDATE`);
- a lock on a name rather than on rows, held for a transaction (exclusive or shared) or for a session, with a "try"
  form that answers at once (PostgreSQL: `pg_advisory_xact_lock`, `pg_advisory_xact_lock_shared`,
  `pg_try_advisory_lock`).

A bulk store's `Read(filter, orderBy, limit, offset)` cannot ask for the row locks, and no store or connector offers
the named lock. FinStat therefore writes both as SQL on the unit of work's connection
(`FinStat.Data/Imports/SourceRecordApplier.cs` in the FinStat repository). The unit of work itself did what was
needed: a store built from the same settings joined the transaction (tested live there). Related: TASK-1154
(several written statements on one connection).

**Decided by the user (2026-12-29):** both building blocks, the locking read and the named (advisory) lock. The user
asked whether the NoSQL providers need them too. Recommendation given, pending the user's confirmation of the provider
scope: SQL only. MongoDB, Cosmos DB, RavenDB and Elasticsearch have no read that locks rows inside a transaction (only
RavenDB has a named-lock-like compare-exchange). The portable work-queue building block there is the conditional update
("claim", `UpdateIfAsync` / `TryUpdateIfStatusAsync`), which every store already has. So the two locks go on a SQL-only
interface the document stores do not implement (a compile error, never a silent no-op), and the docs point to the claim.
SQL providers: the locking read on PostgreSQL, MySQL and SQL Server; the named lock on PostgreSQL and SQL Server
(transaction and session, with a try form), MySQL session-scoped only (GET_LOCK); SQLite refuses both by name.

## Acceptance criteria

- [ ] A decision, recorded here: which of the two the framework offers, on which providers, and what a provider
      that cannot keep the promise does (it refuses; it never reads without the lock).
- [ ] For what is offered: an API on the SQL stores or the connector, used inside a `SqlUnitOfWork`; live tests on
      each provider that has it.

## Out of scope

- A queue abstraction. This is about the two building blocks only.

## Human test plan

N/A — fully covered by automated tests (live databases included).
