---
id: TASK-1123
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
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

- [ ] Reproduced (a `[UtcField]` and a `[JsonField]` value through the overload vs an entity write), or closed with the evidence
- [ ] If real: the overload binds each value in its column's stored form, as the Set path does, with a regression test per provider family

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
