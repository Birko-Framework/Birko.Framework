---
id: TASK-1144
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
priority: P3
assignee: ai
created: 2026-12-24
depends-on: []
blocks: []
findings: [SH-R1224-08]
pr: null
github-issue: null
jira-key: null
---

# An ungrouped aggregate view's empty row differs between MongoDB, RavenDB and the in-memory aggregation

## Context

Read from code: over no documents an aggregate view without GroupBy answers one row (TASK-886); MongoDB writes BSON null for Avg/Min/Max (likely failing to read into a non-nullable property), RavenDB the CLR default 0, the LINQ fallback null.

Spec area: `views-and-aggregation`. Filed from TASK-1134's full regen (2026-12-24, [[EPIC-025]]); specced as it is,
not measured.

**Decision (the user, 2026-12-24): null if the view property is nullable, else the type's default, on every backend** for Avg, Min and Max of an ungrouped aggregate view over no rows (Count and Sum stay 0). The alternative was to require a nullable property and refuse others at Build().

## Acceptance criteria

- [x] Reproduced on MongoDB and RavenDB, or closed
- [x] If real: one answer for the empty row on every backend (decide, record), with tests

## Outcome (2026-12-24)

Measured on every view backend with a view holding `int` / `double` and `int?` / `double?` Avg, Min and Max over no rows:

| Backend | Before | Now |
|---|---|---|
| MongoDB (live) | `FormatException`: BSON null cannot go into an `Int32` | default / null |
| SQL (SQLite) | `InvalidCastException`, TASK-887's refusal ("cannot hold NULL") | default / null |
| RavenDB (live) | default / null already (its empty row leaves members at their default) | unchanged |
| Elasticsearch (live) | default / null already | unchanged |
| Cosmos DB (emulator) | default / null already | unchanged |

**Fix:** `MongoViewStore` drops a BSON null whose view member is a non-nullable value type before deserializing the row
(any row: a group of only nulls is the same case). `FunctionField.Read` (SQL views) sets a non-nullable property to its
default on `NULL`, before the numeric conversion and the MIN / MAX column reader. That reverses TASK-887's refusal for
view properties only; the store's `Aggregate` keeps it, reading into nullable result types.

**Pinned:** `Task1144{Mongo,Sql,Raven,Es,Cosmos}EmptyRowDefaults*Tests`; the MongoDB and SQL ones fail on the old code,
the other three are contract pins. `Task887FunctionFieldTests`' NULL case inverted (rule 56), not deleted. MongoDB.Views
45 live, SQL.Views 4058, Data.SQL 1288, SqLite 3332, SqLite.View 10. Spec `views-and-aggregation` respecced.

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
