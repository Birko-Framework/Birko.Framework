---
id: TASK-1157
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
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

**Scope confirmed by the user (2026-12-29):** SQL only, as recommended above; SQLite refuses both by name.

## Acceptance criteria

- [x] A decision, recorded here: which of the two the framework offers, on which providers, and what a provider
      that cannot keep the promise does (it refuses; it never reads without the lock).
- [x] For what is offered: an API on the SQL stores or the connector, used inside a `SqlUnitOfWork`; live tests on
      each provider that has it.

## Out of scope

- A queue abstraction. This is about the two building blocks only.

## Outcome (2026-12-29)

**Decisions (the user's):** both building blocks, SQL only. The document stores can't lock rows inside a transaction and
keep the conditional-update claim; SQLite refuses by name.

**Locking read.**
- `ISqlLockingReadStore<T>.ReadLockedAsync(filter, orderBy, limit, RowLockWait.Wait | SkipLocked)`, implemented by
  `AsyncDataBaseBulkStore`.
- On the connector: `SelectLockedAsync`.
- The statement is the ordinary read's (`CreateSelectCommand`: same filter translation, ordinal sort keys, paging,
  IN-list refusal) plus the provider's clause from `RowLockedSelect`:
  - PostgreSQL / MySQL: `FOR UPDATE [SKIP LOCKED]`;
  - SQL Server: `WITH (UPDLOCK, ROWLOCK[, READPAST])` placed after the table's alias. SQL Server's read writes
    `FROM [T] AS T`, measured: the first placement before `AS` was a syntax error.
- Refused outside a transaction (`InvalidOperationException`): there, the lock would end with the statement.
- Refused by name on SQLite.
- A SQL Server statement whose table appears other than once is refused, never run unlocked.
- "Continue after the last key" is a condition on the key.

**Named locks** (on `AbstractConnector`):
- `AcquireTransactionLockAsync` / `TryAcquireTransactionLockAsync` (exclusive or shared): held until the transaction
  ends, refused outside one.
- `AcquireSessionLockAsync` / `TryAcquireSessionLockAsync`: a connection of their own until the handle is disposed,
  which releases the lock explicitly before the connection returns to the pool.
- Per provider:

  | Provider | Transaction lock | Session lock |
  |---|---|---|
  | PostgreSQL | advisory xact locks on the name's 64-bit key (SHA-256 of the name) | advisory locks |
  | SQL Server | `sp_getapplock`, owner Transaction | `sp_getapplock`, owner Session |
  | MySQL | refused by name (`GET_LOCK` is session-owned) | `GET_LOCK` / `RELEASE_LOCK`, exclusive only; a name over 64 characters is hashed |
  | SQLite | refused | refused |

**Tests.** `Task1157LockTests`, live on SQLite, PostgreSQL, MySQL and SQL Server, 28/28:
- key-order read after a key;
- refusal outside a transaction;
- a second worker skipping locked rows gets the next ones;
- a waiting worker reads only after the first commits;
- transaction, shared and session locks;
- the refusals by name.

Each worker runs in its own flow (`ExecutionContext.SuppressFlow`), so the second never joins the first's transaction.
Every test releases the first worker in a `finally`: a failed assertion otherwise left a transaction open that blocked
the next test's DROP TABLE (seen in the first split as 3 cascade failures).

- Red before: the API did not exist. With the provider forms neutralised (no lock clause; each lock statement a
  `SELECT 1` reporting success), **13 of 28 failed**: skip and wait on three servers, transaction and shared locks on
  PostgreSQL and SQL Server, session locks on three servers. The other 15 (key order, the outside-transaction refusal,
  the refusals) are contract pins.

**Kept, recorded**
- Async only: FinStat's apply step is async, and no sync caller exists.
- A MySQL locking read ordered by an unindexed column locks every row it scans (InnoDB). The test indexes the key;
  the docs say to.

Respec: `unit-of-work-and-transactions` gains two requirements; five new files mapped. Docs: Birko.Data.SQL `CLAUDE.md`;
Recent Updates entry.

## Human test plan

N/A — fully covered by automated tests (live databases included).
