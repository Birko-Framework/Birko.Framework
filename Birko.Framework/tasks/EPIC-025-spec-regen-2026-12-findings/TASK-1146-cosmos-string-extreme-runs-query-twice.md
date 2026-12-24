---
id: TASK-1146
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
priority: P3
assignee: ai
created: 2026-12-24
depends-on: []
blocks: []
findings: [SH-R1224-10]
pr: null
github-issue: null
jira-key: null
---

# A Cosmos DB view with a string MIN/MAX runs its grouping query twice

## Context

Read from code: `CosmosViewStore` calls `ThrowIfStringOrderUnsoundAsync`, which runs the whole grouping statement before the real one: double request charge, and the two reads are not one snapshot.

Spec area: `views-and-aggregation`. Filed from TASK-1134's full regen (2026-12-24, [[EPIC-025]]); specced as it is,
not measured.

## Acceptance criteria

- [ ] Measured (request charge of one read), or closed
- [ ] If real: one query answers both, or the cost is documented and decided

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
