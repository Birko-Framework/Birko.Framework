---
id: TASK-032
feature: FEATURE-011
parent: STORY-022
status: done
priority: P2
assignee: ai
created: 2026-05-28
depends-on: []
blocks: []
pr: null
github-issue: null
jira-key: null
---

# Birko.Data.*.ViewModel CRUD tests

## Context

CRUD pattern tests on the `Birko.Data.*.ViewModel` repositories. Confirms the abstract `MapToModel` + lazy-init template-method works correctly across platforms.

## Acceptance criteria

- [x] Test project(s) exist for ViewModel repositories
- [x] CRUD round-trip per platform (at least SQL + MongoDB + ElasticSearch + RavenDB)
- [x] `MapToModel` override exercised
- [x] Paging + filtering exercised
- [x] FluentAssertions assertions
- [x] Wired into `Birko.Framework.slnx`

## Out of scope

- Performance benchmarks

## Done (2026-12-12)

The ViewModel test projects existed when picked (one per backend, all in the `.slnx`), but the per-backend ones
checked only construction and store unwrapping: no backend's repository was round-tripped on its real store.

Added `tests/Shared/StoreContract/ViewModelCrudContract.cs`, linked into six backends' ViewModel suites, each through
its own repository class (`MapToModel` calls the contract's `Map`):

- create then read (the view carries the store's new identity), update of the mapped fields that keeps a column the
  view model does not map (`Note`), delete of one row only, a paged read that is a stable window of the whole, and
  a filtered read that agrees with `CountAsync`.
- Offline: JSON, XML, SQLite (`AsyncDataBaseRepository<SqLiteConnector, …>`). Live: MongoDB, Elasticsearch,
  RavenDB, each gated on its `BIRKO_*` variable like the store contracts and added to its job in `live-tests.yml`.

Measured: 5/5 on all six (live against the local Docker servers with `BIRKO_REQUIRE_LIVE=1`); with the JSON
repository's mapping broken on purpose (Qty dropped), 3 of 5 fail. Not added: PostgreSQL / SQL Server / MySQL
(the SQL repository is one class, exercised on SQLite), Cosmos DB, InfluxDB and TimescaleDB.

