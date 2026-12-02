---
id: TASK-1042
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: todo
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

# Security.Grants on any backend: its store over IStoreFactory instead of SQL only

## Context

The user's decision (2026-12-02), from the store-factory survey at [[TASK-1032]]. `Birko.Security.Grants.SQL` (175
lines) puts the grants on an `AsyncDataBaseBulkStore`. Nothing in it is SQL-specific beyond that store type, so a store
over `IStoreFactory` would run grants on every backend, as TASK-1013 did for the OAuth server.

Consumers (measured 2026-12-02): Presenter (`Presenter.Birko.Core`, `Presenter.Host/Identity/IdentityStores.cs`) and
Symbio use Grants. Their SQL tables must keep working: same table and column names, or a written migration.

## Acceptance criteria

- [ ] A factory-backed grants store, and a registration that takes an `IStoreFactory` (as `AddOAuthServerStores(factory)`)
- [ ] The grants store tests bound to it on SQLite offline and on the live backends, green with `BIRKO_REQUIRE_LIVE=1`
- [ ] Presenter's and Symbio's existing SQL tables read back through it unchanged, proven by a test against a table the
      SQL store created; or the package is kept as a thin SQL entry point over the factory store
- [ ] Whether `Birko.Security.Grants.SQL` is removed or kept is decided with the user at planning, with the consumers'
      migration written down; `CLAUDE.md` § Recent Updates notes it; Presenter and Symbio told

## Out of scope

- The grant model and its evaluation.

## Human test plan

To be written at planning if a consumer-visible path changes (sign-in and a granted action in Presenter and Symbio).

## Implementation plan

_Populated by `/tasks plan TASK-1042` — leave empty until then._
