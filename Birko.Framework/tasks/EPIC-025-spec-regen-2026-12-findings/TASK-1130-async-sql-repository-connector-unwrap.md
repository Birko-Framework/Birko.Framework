---
id: TASK-1130
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
priority: P3
assignee: ai
created: 2026-12-23
depends-on: []
blocks: []
findings: [SH-R1223-08]
pr: null
github-issue: null
jira-key: null
---

# AsyncSqlModelRepository.Connector does not unwrap its store, unlike the other SQL repositories

## Context

Read from code: `AsyncSqlModelRepository<T>.Connector` reads `(Store as ISqlConnectedStore)?.Connector` without unwrapping decorators. Harmless today, because the constructor only accepts the SQL store itself, but it differs from how the other SQL repositories resolve `Connector`, so a future constructor taking a decorated store would get null.

Spec area: `repository-contract`. Filed from the 2026-12-23 spec regen ([[EPIC-025]]).

## Acceptance criteria

- [ ] Decide: align it with the others (unwrap), or record why not
- [ ] A test pins the chosen behaviour

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
