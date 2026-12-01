---
id: TASK-1031
parent: null
# status: todo | in-progress | verify | done | cancelled
status: todo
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

- [ ] `live-tests.yml` has an Elasticsearch job: `elasticsearch:7.17.25`, `discovery.type=single-node`,
      `xpack.security.enabled=false`, waiting on `/_cluster/health` before the tests, `BIRKO_ES_URL` set
- [ ] The job runs every test project that reads `BIRKO_ES_URL` (find them with a grep, list them in the job)
- [ ] The job is green on GitHub, its run linked here; a suite that fails there is filed, not removed from the list
- [ ] The job's `paths:` trigger covers the projects it runs

## Out of scope

- Fixing a defect the new job finds: each is its own task.

## Human test plan

N/A — the CI run is the test.

## Implementation plan

_Populated by `/tasks plan TASK-1031` — leave empty until then._
