---
id: TASK-1171
parent: STORY-054
# status: todo | in-progress | verify | done | cancelled
status: todo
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

- [ ] Inside an open transaction or unit of work, index create, drop and exists run on that connection and transaction
      (PostgreSQL, SQL Server, SQLite), so a rolled-back migration leaves no index behind
- [ ] MySQL's implicit commit is handled explicitly: refused inside a transaction, or documented and tested as committing
- [ ] Outside a transaction, behaviour is unchanged
- [ ] Live regression tests per provider, red with the own-connection path restored

## Human test plan

N/A — headless framework behaviour, fully covered by automated (live) tests.
