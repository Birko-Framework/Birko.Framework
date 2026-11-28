---
id: TASK-942
parent: null
feature: null
status: done
priority: P2
assignee: unassigned
created: 2026-11-19
depends-on: [TASK-941]
blocks: []
related: [TASK-296, TASK-285]
findings: []
pr: null
github-issue: null
jira-key: null
---

# A SQLite read that hits "no such table" answers empty even when the table exists

## Context

Option (c) of DraCode's report (its TASK-177), filed by the user's decision, 2026-11-19, alongside [[TASK-941]].

A read through `AbstractAsyncConnector.ReadOnAsync` (and its sync twin `RunReaderCommandOn`) answers a missing-table
error with an empty result when `missingTableIsEmpty` is true (TASK-285). That is right when the table really is not
there yet. On SQLite's rollback journal, though, a pooled handle can carry a schema image older than a committed
`CREATE TABLE` (TASK-296), so "no such table" can come from a table that exists and has rows — and the read answers
empty with no error. Rule 26: a reader that answers an error with an empty result must swallow exactly one thing.

TASK-296 removed the trigger for `SqLiteSettings` callers by defaulting to WAL, and TASK-941 does the same for plain
`PasswordSettings`. The case left open is a database **not** on WAL:
- a caller who chose `SqLiteSettings.JournalMode = "DELETE"` or null;
- a file where WAL does not engage (network file systems, no shared memory); the connector records it on
  `JournalModeInEffect`, but the read does not look.

## To decide (measure first)

- Can a stale-schema "no such table" still be produced on main after TASK-941 in each of those cases? DraCode's
  deterministic recipe (pooled handle loads an empty schema; another connection creates the table and inserts; the
  stale handle is the only idle one; `BEGIN EXCLUSIVE` elsewhere) is the reproduction to start from.
- If it can: on SQLite, retry once on a fresh (unpooled) connection before answering empty, or throw when the
  connector's `JournalModeInEffect` is not `wal`, or something else. The decision is the user's; it should be priced on
  the steady state (rule 10) and must not widen the catch to anything but a missing table.
- Other providers: TASK-296 measured PostgreSQL with no analogue (server-side catalogue). Confirm the change stays
  SQLite-only.

## Acceptance criteria

- [x] Each open case is measured on main and the result recorded, red test or falsified (rule 54).
- [x] If a case reproduces: the read returns the rows, or fails loudly, instead of answering empty.

## Implementation plan

1. **Reproduce through the store, deterministically** (`tests/Birko.Data.SQL.SqLite.Tests`, a new test class). DraCode's
   recipe: a store initialised on a `DELETE`-journal file; the table dropped and recreated with a row by an unpooled
   connection after the pool's one idle handle has loaded the schema without it; `BEGIN EXCLUSIVE` held on another
   connection; then a read, a count and a filtered read through the store, async and sync. Expected red: they answer
   empty / 0 while the table has a row.
2. **The WAL control**: the same recipe on the shipped default. Expected green (readers are not blocked, so SQLite can
   re-check the schema), which also proves the recipe is not broken.
3. **The other open cases map onto 1**: `JournalMode = null` on a fresh file is the rollback journal, and a file where
   WAL does not engage reports a rollback mode in `JournalModeInEffect`; record that rather than fake a network drive.
4. **Bring the user the remedy choice with the numbers** (retry once on an unpooled connection before answering empty;
   throw when not on WAL; other), priced on the steady state (rule 10): the retry costs nothing unless the error fires.
   The catch stays exactly "missing table" (rule 26); other providers untouched (TASK-296 measured PostgreSQL clean).
5. Fix, turn the red tests green, keep the WAL control, docs (SQLite README / CLAUDE.md), Recent Updates.

## Progress log

- 2026-11-28 **Reproduced on main, deterministically** (`StaleSchemaReadTests`, DraCode's recipe through `AsyncSQLiteStore`):
  with `JournalMode = "DELETE"` and with `null` (a fresh file is the rollback journal), `CountAsync` answers **0** while
  the table holds **1** row (checked on an unpooled connection first). On WAL the same recipe reads the row (the
  control). A file where WAL does not engage runs a rollback mode, so it is the same case (`JournalModeInEffect` says
  so); not faked. Also seen: the escape handler's schema re-ensure runs `CREATE TABLE` on the same call and waits on
  the lock.
- 2026-11-28 **The user chose the remedy:** retry once on a fresh connection, then empty (over throwing off WAL, or
  recording only).

## Evidence 2026-11-28

- **Fix:** `AbstractConnectorBase.CreateSchemaFreshConnection` (null by default; `SqLiteConnector` returns its connection
  unpooled). The four places that answer a missing table as empty (sync and async reader, sync and async count) run the
  statement once more on it, outside a transaction only, and answer empty only when the table is missing there too.
  The catch is unchanged: a missing table, nothing else (rule 26). A held lock now waits the busy timeout and fails
  with "database is locked" rather than answering empty.
- **Tests:** `StaleSchemaReadTests` 7. Red without the fix: the 4 rollback-journal reads (sync, async; `DELETE`, null)
  answered 0 for a table with 1 row. Green with it. Guards passing both ways: a table that really is missing still
  reads empty (2), and the WAL control (1).
- **Regression:** SQLite 3221, Views 4051, Migrations.SQL 267, Localization.SQL 148, Tenant 94, Models.SQL 73,
  BackgroundJobs.SQL 68, Providers 65, View.Migrations 47, Caching 43, EventSourcing.SQL 37, Users.SQL 34, Grants.SQL
  27, StoreFactory 26, Outbox.SQL 25, AI.Resilience.Data 24, Health.Data.SQL 23, ViewModel 20, SqLite.View 10, Sync.Sql
  9, OAuth StoreFactory 264; live PostgreSQL 2629, MySQL 2651, SQL Server 2685. Solution, DraCode.Birko and
  Symbio.Birko build.
- **Consumer effect:** DraCode's `SqliteJournalModeTests.On_the_rollback_journal_a_stale_pooled_handle_reads_an_existing_table_as_empty`
  documented this bug with the lock held for the whole read; it now gets the lock error after 30 s, as intended.
  DraCode was told how to update it. DraCode's stores use WAL and are unaffected.

## Human test plan

N/A — fully covered by automated tests.
