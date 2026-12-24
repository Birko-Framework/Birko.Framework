---
id: TASK-1137
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
priority: P3
assignee: ai
created: 2026-12-24
depends-on: []
blocks: []
findings: [SH-R1224-01]
pr: null
github-issue: null
jira-key: null
---

# A ViewDefinition still changes when its builder is reused after Build()

## Context

Read from code: `ViewDefinitionBuilder.Build()` hands out `AsReadOnly()` wrappers over the builder's own field, join, aggregate and group-by lists instead of copies, so a builder used again after `Build()` changes a definition already registered or held by a store, unvalidated. The class doc calls the result immutable.

Spec area: `views-and-aggregation`. Filed from TASK-1134's full regen (2026-12-24, [[EPIC-025]]); specced as it is,
not measured.

## Acceptance criteria

- [ ] Reproduced (build, register, add a field to the builder, observe the registered definition), or closed
- [ ] If real: `Build()` copies its lists, with a test

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
