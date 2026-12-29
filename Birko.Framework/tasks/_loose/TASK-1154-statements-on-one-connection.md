---
id: TASK-1154
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
priority: P3
assignee: ai
created: 2026-12-24
depends-on: []
blocks: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# Run several written statements on one connection inside one transaction

## Context

Asked by the FinStat session (its TASK-003), filed by the user's choice (2026-12-24). `DoCommandWithTransactionAsync` runs one command per call; statements that must share one connection (a temporary table lives on it) and one transaction have no public entry point short of a unit of work, so FinStat opens its own connection from `CreateConnection(settings)`.

## Acceptance criteria

- [x] A public way to run several statements on one connection in one transaction, or inside an open `SqlUnitOfWork`, without the consumer creating its own connection
- [x] Rules 6 and 7 (boundary width, schema-ensure participation) respected; tests, live PostgreSQL included

## Outcome (2026-12-29)

**What changed.** `AbstractConnector.RunInTransactionAsync(Func<SqlTransactionContext, Task>)` gives a body ONE
connection and ONE transaction. A result-returning form and sync twins `RunInTransaction` exist too. Built on the
connector's own boundary producer, `RunAtomicallyAsync` / `RunAtomically`:
- Inside an open boundary for the same settings (a `SqlUnitOfWork`, a store's transaction context, an enclosing call),
  the body gets that boundary's connection and transaction, and the owner commits or rolls back.
- Otherwise one connection and transaction are opened and published as the ambient boundary. They are committed when the
  body returns and rolled back when it throws or is cancelled.
- So a same-settings store used inside the body joins it (rule 6), and its lazy schema-ensure participates (rule 7).
- The body creates its commands on `ctx.Connection` with `ctx.Transaction`, and can use a provider API on the same
  connection (Npgsql's binary COPY, as FinStat's stager does). It must not commit, roll back or dispose them.

**Judgement calls**
- *Hand over the connection, not another command helper.* FinStat's staging step mixes an advisory lock, a `FOR UPDATE`
  read, a temporary table, Npgsql's COPY and set-based statements. Only the connection and transaction serve all of them.
- *Reuse `SqlTransactionContext`* (the pair a unit of work already exposes) rather than a new type.
- *A sync twin* because `RunAtomically` has one and the stores have sync paths; no extra cost.

**Tests.** `Task1154RunInTransactionTests`, live on SQLite, PostgreSQL, MySQL and SQL Server, 16/16:
- a temporary table across four statements;
- a store write that commits with the body and rolls back with it;
- inside a `SqlUnitOfWork`, the same connection and transaction, undone by its rollback;
- a store first initialised inside a failed body works afterwards.
- Red before: no such API existed. Against the naive form FinStat writes today (its own connection and transaction, not
  published, not joining a unit of work), **12 of 16 failed**: the store, unit-of-work and rule-7 cases on all four
  providers. The temporary-table cases pass either way: contract pins.

Respec: `unit-of-work-and-transactions` gains the requirement and three scenarios; the new file is mapped to it. Docs:
Birko.Data.SQL `CLAUDE.md`; Recent Updates entry.

**For FinStat:** `SourceRecordStager` and `SourceRecordApplier` can replace `CreateConnection(_settings)` +
`BeginTransactionAsync` with `_connector.RunInTransactionAsync(async ctx => { ... })`. The COPY keeps
`(NpgsqlConnection)ctx.Connection`.

## Human test plan

N/A — fully covered by automated tests (live PostgreSQL included).
