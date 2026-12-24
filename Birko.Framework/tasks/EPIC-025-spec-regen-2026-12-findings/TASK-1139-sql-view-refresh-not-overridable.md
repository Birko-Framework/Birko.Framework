---
id: TASK-1139
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
priority: P2
assignee: ai
created: 2026-12-24
depends-on: []
blocks: []
findings: [SH-R1224-03]
pr: null
github-issue: null
jira-key: null
---

# SqlViewManager.RefreshAsync is not virtual, so a materialized or indexed view is never refreshed

## Context

Read from code: `SqlViewManager.RefreshAsync` is a no-op whose comment says derived classes override it for PostgreSQL materialized and SQL Server indexed views, but it is not `virtual`; a subclass can only re-implement the interface method, and the manager itself never refreshes a materialized view.

Spec area: `views-and-aggregation`. Filed from TASK-1134's full regen (2026-12-24, [[EPIC-025]]); specced as it is,
not measured.

## Acceptance criteria

- [x] Reproduced on PostgreSQL (a materialized view read after a source change through the manager), or closed
- [x] If real: refresh works through the manager for the providers that need it, with a test

## Outcome (2026-12-24)

**Rescoped: no view goes stale, but the extension point was broken.** `SqlViewManager.EnsureAsync` only creates
ordinary views (`CreateView` / `CreateViewAsync`), which the server keeps current; SQL Server indexed views are maintained
by the server too. A PostgreSQL materialized view is created and refreshed through its connector
(`CreateMaterializedView`, `RefreshMaterializedView(Async)`), outside this manager. So the "never refreshed" premise does
not hold for any view the manager makes. What was wrong: `RefreshAsync`'s comment promised that derived classes
override it for materialized and indexed views, and it was not `virtual`, so a subclass could only re-implement the
interface method, and a call through the base type still did nothing. Priority as filed (P2) overstated it.

**Fix:** `RefreshAsync` is `virtual`; the base stays a no-op, its doc now says why and where a materialized view is
refreshed. A PostgreSQL-specific manager was not added: no consumer manages a materialized view through `IViewManager`.

**Pinned:** `Task1139SqlViewManagerRefreshTests`: an override is reached through the base type and through the
interface (these do not compile against the old code, which is their failure mode); the base no-op is a contract pin.
Data.SQL.Views 4054/4054. Spec `views-and-aggregation` respecced (the refresh scenario).

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
