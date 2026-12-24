---
id: TASK-1138
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
priority: P3
assignee: ai
created: 2026-12-24
depends-on: []
blocks: []
findings: [SH-R1224-02]
pr: null
github-issue: null
jira-key: null
---

# Elasticsearch view Ensure never updates an index that already exists

## Context

Read from code: `ElasticSearchViewManager.EnsureAsync` returns as soon as the destination index exists, so a changed definition never reaches it, while `IViewManager` documents Ensure as create-or-update and the SQL, MongoDB and RavenDB managers replace.

Spec area: `views-and-aggregation`. Filed from TASK-1134's full regen (2026-12-24, [[EPIC-025]]); specced as it is,
not measured.

**Decision (the user, 2026-12-24): drop and recreate on every Ensure**, as the SQL, MongoDB and RavenDB managers replace their view, accepting that the externally filled data is wiped each time. Options were: keep create-only and document it (recommended), drop and recreate, or refuse when the index exists.

## Acceptance criteria

- [x] Reproduced, or closed with the evidence
- [x] If real: decide what updating means for an externally populated index (record it), implement or document it, with a test

## Outcome (2026-12-24)

**Real, and decided by the user: replace.** `ElasticSearchViewManager.EnsureAsync` returned as soon as the destination
index existed, so a changed definition never reached it, while `IViewManager` documents Ensure as create-or-update and
the SQL, MongoDB and RavenDB managers replace their view. Reproduced live (Elasticsearch 7.17): a second Ensure kept the
document written after the first.

**Fix:** an existing destination index is deleted (`InvalidOperationException` naming the index when that fails) and
created again with dynamic mapping. What an external process wrote into it is gone and must be filled again, the
accepted cost of the decision.

**Pinned:** `Task1138EsViewEnsureReplacesLiveTests` (a second Ensure leaves an empty index), failing on the old code with
the old document still there. ES.Views 46/46 live. Spec `views-and-aggregation` respecced (the requirement retitled and
its scenario replaced); the project's CLAUDE.md and README say so.

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
