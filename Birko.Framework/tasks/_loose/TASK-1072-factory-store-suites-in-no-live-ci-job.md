---
id: TASK-1072
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P3
assignee: agent
created: 2026-12-07
depends-on: []
blocks: []
related: [TASK-1031, TASK-1042, TASK-1043]
findings: []
pr: null
github-issue: null
jira-key: null
---

# The grants, outbox and OAuth-server factory suites run live in CI only for Elasticsearch

## Context

Found by TASK-1031 (2026-12-07). `Birko.Security.Grants.Stores.Tests`, `Birko.EventBus.Outbox.Stores.Tests` and
`Birko.Security.OAuth.Server.StoreFactory.Tests` each run one contract over every backend through `IStoreFactory`. The
`elasticsearch` job in `live-tests.yml` now runs their Elasticsearch classes, but the `sql`, `mongo`, `cosmos` and
`raven` jobs do not list them (they list the workflow and sync factory suites only). So their PostgreSQL, MySQL, SQL
Server, MongoDB, Cosmos DB and RavenDB classes run only on a developer machine with the servers up. TASK-1046's grant
tests on SQL Server and MySQL found a real defect that way (an index on an unbounded column), on a local run.

## Acceptance criteria

- [x] The `sql`, `mongo`, `cosmos` and `raven` jobs run these three suites filtered to their own backends' classes, as
      they already do for `Birko.Workflow.Stores.Tests` and `Birko.Data.Sync.StoreFactory.Tests`.
- [x] Each class name pattern is checked against the suite (a filter matching nothing passes silently).
- [x] Green on GitHub, the run linked here; a suite that fails there is filed, not removed.

## Human test plan

N/A: the CI run is the test.

## Progress (2026-12-07)

Each of the four jobs runs the three suites filtered to its classes: SQL `PostgreSql|MySql|MSSql` (the pattern the job
already uses), MongoDB / Cosmos DB / RavenDB by each suite's own class name (`MongoDBGrantStores`,
`MongoDBOutboxStore`, `MongoDBFactoryOAuth`, likewise for the other two). Every pattern run locally with
`BIRKO_REQUIRE_LIVE=1` against the live containers, all green and none empty: SQL 21 + 54 + 87, MongoDB, Cosmos DB and
RavenDB 7 + 18 + 29 each (339 tests). ## Done (2026-12-07)

Green on GitHub: live-tests run 47884170945 (commit 0e99804e). The three suites ran in all four jobs with the same counts
as locally (SQL 21 + 54 + 87; MongoDB, Cosmos DB and RavenDB 7 + 18 + 29 each), none skipped, none empty.
