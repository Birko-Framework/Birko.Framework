---
id: TASK-1041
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

# One sync knowledge store over IStoreFactory, replacing the seven per-backend packages

## Context

The user's decision (2026-12-02), from the store-factory survey at [[TASK-1032]]. `Birko.Data.Sync.{Sql, MongoDb,
RavenDB, Json, Xml, CosmosDB, ElasticSearch}` each carry their own `*SyncKnowledgeItem : AbstractModel,
ISyncKnowledgeItem` and a thin subclass of that backend's store implementing the knowledge-store interface (124–233
lines each). This is the shape TASK-1013 collapsed for OAuth and TASK-1032 collapses for Workflow: one model, one store
over `IStoreFactory`, which also brings SQLite and any future backend.

Measured 2026-12-02: no consumer in `Birko/Consumers` references a `Birko.Data.Sync.<backend>` package or a
`*SyncKnowledgeStore` type (Birko.Sandbox imports the projitems only through the framework aggregator).
`Birko.Data.Sync.Tenant` is a decorator, not a backend, and stays.

## Acceptance criteria

- [ ] A factory-backed sync knowledge store (sync and async, as the packages offer), with one `[Table]`-attributed model
      that carries what each backend needs
- [ ] The existing sync contract tests (or a new shared contract) bound to it on InMemory and SQLite offline and every
      live backend, green with `BIRKO_REQUIRE_LIVE=1`
- [ ] The seven packages, their tests, and their `.slnx` / workspace / aggregator registrations and docs removed;
      `CLAUDE.md` § Recent Updates notes it (breaking for anyone outside the measured consumers)
- [ ] Data written by a per-backend store reads back through the factory store (same table / collection and field
      names), or the migration is written down

## Out of scope

- `Birko.Data.Sync.Tenant` and the sync algorithm itself.

## Human test plan

N/A — fully covered by automated tests.

## Implementation plan

_Populated by `/tasks plan TASK-1041` — leave empty until then._
