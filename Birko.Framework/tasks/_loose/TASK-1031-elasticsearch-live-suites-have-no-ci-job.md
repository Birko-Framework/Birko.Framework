---
id: TASK-1031
parent: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P3
assignee: agent
created: 2026-12-01
depends-on: []
blocks: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# Elasticsearch live suites run only on a developer machine: live-tests.yml has no Elasticsearch job

## Context

Spawned from [[TASK-446]] (2026-12-01). `.github/workflows/live-tests.yml` starts PostgreSQL, MySQL, SQL Server,
TimescaleDB, MongoDB, Cosmos DB, RavenDB, Redis and InfluxDB, but not Elasticsearch. Every suite gated on
`BIRKO_ES_URL` therefore skips in CI and runs only where someone has a local `birko-live-es` container. Among them:
`Birko.Workflow.ElasticSearch.Tests` (TASK-613's keyword-field suite and TASK-446's store contract), and the
Elasticsearch suites under `Birko.Data.ElasticSearch.Tests` and its siblings.

`BIRKO_REQUIRE_LIVE=1` is set workflow-wide, so adding a job means its suites must pass, not skip.

## Acceptance criteria

- [x] `live-tests.yml` has an Elasticsearch job: `elasticsearch:7.17.25`, `discovery.type=single-node`,
      `xpack.security.enabled=false`, waiting on `/_cluster/health` before the tests, `BIRKO_ES_URL` set
- [x] The job runs every test project that reads `BIRKO_ES_URL` (find them with a grep, list them in the job)
- [x] The job is green on GitHub, its run linked here; a suite that fails there is filed, not removed from the list
- [x] The job's `paths:` trigger covers the projects it runs

## Out of scope

- Fixing a defect the new job finds: each is its own task.

## Human test plan

N/A — the CI run is the test.

## Implementation plan

_Populated by `/tasks plan TASK-1031` — leave empty until then._

## Progress (2026-12-07)

`live-tests.yml` job `elasticsearch`: `elasticsearch:7.17.25` single-node, security off, 1 GB heap, ready on
`/_cluster/health?wait_for_status=yellow`. Every project that reads `BIRKO_ES_URL` (grep, 12):
- whole: Birko.Data.ElasticSearch.Tests, .Views.Tests, Birko.Data.EventSourcing.ElasticSearch.Tests,
  Birko.Data.Migrations.ElasticSearch.Tests, Birko.BackgroundJobs.ElasticSearch.Tests, Birko.Health.Data.ElasticSearch.Tests;
- filtered to their Elasticsearch classes (they span every backend): Birko.Data.StoreFactory.Tests,
  Birko.Data.Sync.StoreFactory.Tests, Birko.EventBus.Outbox.Stores.Tests, Birko.Security.Grants.Stores.Tests,
  Birko.Security.OAuth.Server.StoreFactory.Tests, Birko.Workflow.Stores.Tests.
`paths:` gains Outbox, Grants, OAuth.Server and Health.Data (sources and tests). Run locally first, the same commands
against the local birko-live-es (same image and settings) with `BIRKO_REQUIRE_LIVE=1`: all 12 green, 998 tests.

Found on the way, not in scope: the Outbox, Grants and OAuth.Server factory suites run in no live job for any other
backend either (the SQL, MongoDB, Cosmos DB and RavenDB jobs do not list them), so their live classes for those backends
run only on a developer machine.

## Done (2026-12-07)

Green on GitHub: live-tests run 47866510232 (commit 990dee62), job "Elasticsearch", the same 12 projects and 998 tests
as locally, none skipped; every other live-tests job green in the same run. The gap above is filed as TASK-1072.
