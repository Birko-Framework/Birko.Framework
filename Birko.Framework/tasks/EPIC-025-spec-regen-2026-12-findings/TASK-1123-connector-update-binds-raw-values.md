---
id: TASK-1123
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
priority: P2
assignee: ai
created: 2026-12-23
depends-on: []
blocks: []
findings: [SH-R1223-01]
pr: null
github-issue: null
jira-key: null
---

# The connector's Update(Table, values, conditions) binds values raw, not in the column's stored form

## Context

Read from code: `Update(Table, values, conditions)` and its async twin bind the caller's values as given, while the `PropertyUpdate` Set path converts each through the field's `ToStoredValue` (TASK-596). A `[UtcField]` or `[JsonField]` value written through the connector overload would be stored differently from the same value written by an entity save. TASK-217 found no caller of this overload.

Spec area: `bulk-filter-operations`. Filed from the 2026-12-23 spec regen ([[EPIC-025]]).

## Acceptance criteria

- [x] Reproduced (a `[UtcField]` and a `[JsonField]` value through the overload vs an entity write), or closed with the evidence
- [x] If real: the overload binds each value in its column's stored form, as the Set path does, with a regression test per provider family

## Outcome (2026-12-23)

**Reproduced on SQLite**, each value written once through an entity update and once through `Update(Table, values)`:
a `TimeSpan` was written as the text `"01:30:00"` and could not be read back (`FormatException`); a `[UtcField]` local
18:30 was stored as given and read back as 18:30, where the entity path stored and read 17:30 UTC; a `[JsonField]` object
could not be bound at all (the driver has no mapping for it). A null wrote null both ways.

**Fix:** `SetListFromValues` (shared by the sync and async overloads) resolves each key to its field with
`DataBase.FindFieldIn` (now internal: the lookup `ResolveFieldNameIn` already used, so the column name and the stored form
come from one field) and binds `field.ToStoredValue(value)`, the producer an entity write and the PropertyUpdate Set path
use (TASK-596).

**Pinned:** `Task1123TableValuesUpdateStoredFormTests` (8, sync and async): **6 fail on the old code** (the three stored
forms, both overloads); the null cases pass on both (contract pins). TASK-217's `TableValuesUpdateTests` still pass. Data.SQL
1288, Data.SQL.SqLite 3330. Spec `bulk-filter-operations` respecced (the TASK-217 requirement, one scenario). Still no
caller of this overload in the framework or the consumers (TASK-217's survey).

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
