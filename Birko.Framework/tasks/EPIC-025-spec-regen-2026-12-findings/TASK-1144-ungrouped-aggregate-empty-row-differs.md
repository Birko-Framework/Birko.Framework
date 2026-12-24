---
id: TASK-1144
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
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

- [ ] Reproduced on MongoDB and RavenDB, or closed
- [ ] If real: one answer for the empty row on every backend (decide, record), with tests

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
