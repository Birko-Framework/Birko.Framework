---
id: TASK-1140
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
priority: P3
assignee: ai
created: 2026-12-24
depends-on: []
blocks: []
findings: [SH-R1224-04]
pr: null
github-issue: null
jira-key: null
---

# SQL and MongoDB view Ensure(null) throw NullReferenceException

## Context

Read from code: `SqlViewManager.EnsureAsync` and `MongoViewManager.EnsureAsync` dereference a null definition, while the RavenDB, Elasticsearch and Cosmos DB managers throw `ArgumentNullException`.

Spec area: `views-and-aggregation`. Filed from TASK-1134's full regen (2026-12-24, [[EPIC-025]]); specced as it is,
not measured.

## Acceptance criteria

- [x] Reproduced, or closed
- [x] If real: every manager throws `ArgumentNullException`, with a test

## Outcome (2026-12-24)

**Real.** `SqlViewManager.EnsureAsync` and `MongoViewManager.EnsureAsync` dereferenced a null definition
(`NullReferenceException`); the RavenDB, Elasticsearch and Cosmos DB managers throw `ArgumentNullException`.

**Fix:** both throw `ArgumentNullException` (`definition`) first.

**Pinned:** `Task1140SqlEnsureNullTests`, `Task1140MongoEnsureNullTests` (no server contacted), each failing on the old
code. SQL.Views 4055, MongoDB.Views 43. The views spec's manager requirement already lists the five managers' null
handling as found at TASK-1134; respecced to the one answer.

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
