---
id: TASK-1171
parent: STORY-054
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: ai
created: 2026-12-30
depends-on: []
blocks: []
related: [TASK-192, TASK-1154]
findings: [SH-L215]
pr: null
github-issue: null
jira-key: null
---

# Index management DDL runs on its own connection, outside the caller's transaction

## Context

Spawned from [[TASK-192]], which confirmed SH-L215 against the code. `SqlIndexManager.CreateConnection()` opens a fresh
connection from `Connector.CreateConnection(Connector.Settings)` for every `CreateAsync` / `DropAsync` / `ExistsAsync`.
- A migration that creates an index and then fails leaves the index behind.
- On a re-run, `IF NOT EXISTS` masks the create, so the schema silently diverges from the migration ledger.
- `ExistsAsync` cannot see uncommitted DDL from the transaction driving the migration.

Rules 6 and 7 apply: a boundary is only as wide as its narrowest participant, and schema-ensure takes part in the
caller's boundary.

Not fixed in TASK-192 because it needs design:
- the index manager has to find and join an ambient `SqlUnitOfWork` or `RunInTransactionAsync` context (TASK-1154);
- MySQL commits DDL implicitly (rule 35), so on MySQL "joining" cannot mean rollback, and that has to be refused or
  routed around, not assumed.

## Acceptance criteria

- [x] Inside an open transaction or unit of work, index create, drop and exists run on that connection and transaction
      (PostgreSQL, SQL Server, SQLite), so a rolled-back migration leaves no index behind
- [x] MySQL's implicit commit is handled explicitly: refused inside a transaction, or documented and tested as committing
- [x] Outside a transaction, behaviour is unchanged
- [x] Live regression tests per provider, red with the own-connection path restored

## Outcome (2026-12-31)

`SqlIndexManager` runs index create, drop, exists and list on the caller's open transaction against the same database,
when the provider's DDL is transactional. That covers an ambient boundary: `SqlUnitOfWork`, `RunInTransactionAsync`, or a
migration's boundary.
- **PostgreSQL, SQL Server, SQLite:** a rolled-back transaction takes its index with it, and `ExistsAsync` sees
  uncommitted DDL. Every statement used to run on a connection of its own (SH-L215).
- **MySQL (rule 35):** DDL is not transactional, so the index keeps its own connection, commits independently, and never
  commits the caller's transaction. That is the connector's own DDL policy (`DdlSurvivesRollback`), now explicit and
  tested.
  - Measured live: an index on a table the caller's open transaction has written waits for that transaction (a metadata
    lock). This is documented.
  - Refusing index DDL inside a MySQL transaction was rejected, because it would break MySQL migrations run with
    `UseTransaction = true`.
- **Outside a transaction:** unchanged.

**Proof.** `Task1171IndexDdlTransactionTests` (SQLite, offline, 2) and `Task1171IndexDdlTransactionLiveTests` on
PostgreSQL, SQL Server and MySQL, run live in Docker. Each fails with the fix broken:
- PostgreSQL and SQL Server fail with the own-connection path restored; the index survives the rollback.
- SQLite fails the same way: the own connection waits 30 s on the transaction's write lock, then errors.
- MySQL fails when forced to join the transaction, because the caller's insert is committed.

The first live run failed on the test model: an unbounded string is `NVARCHAR(MAX)` / `TEXT`, which neither server can
index. The test column was given a length.

**Regression.** The 36 SQL-importing suites ran live against PostgreSQL, MySQL and SQL Server: 35 green. The PostgreSQL
suite had 3 failures in that 3-way parallel run and 2 in a second 4-suite run. The failing tests were `Task1027` /
`Task1037` log-model tests: database create/drop, 30 s Npgsql stream timeouts, with no index or transaction path. Measured
before concluding:

| Run | Result |
|---|---|
| PostgreSQL suite alone, with the change | 3017 of 3017 |
| The two tests alone, three times | Green each time |
| The same 4-suite load without the change | 3016 of 3016, 2m31s |
| The same load again with the change | 3016 of 3016, 2m30s |

The failures did not follow the change, so they are recorded as load contention on the local server.

Respecced `schema-index-and-ddl`: the requirement title is rewritten, because it asserted "opens its own connection",
and the scenarios now cover the rolled-back index and the MySQL case.

**Human test plan:** N/A — headless framework behaviour, fully covered by automated (live) tests.

## Human test plan

N/A — headless framework behaviour, fully covered by automated (live) tests.
