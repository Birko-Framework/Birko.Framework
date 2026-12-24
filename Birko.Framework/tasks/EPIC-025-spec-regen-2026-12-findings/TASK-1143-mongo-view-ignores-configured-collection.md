---
id: TASK-1143
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
priority: P2
assignee: ai
created: 2026-12-24
depends-on: []
blocks: []
findings: [SH-R1224-07]
pr: null
github-issue: null
jira-key: null
---

# A MongoDB view ignores the collection name a store is configured with

## Context

Read from code: `MongoViewTranslator.GetCollectionName` is `StorageName.Of(type)`, so a view over a store whose collection name is set explicitly reads a different collection, silently.

Spec area: `views-and-aggregation`. Filed from TASK-1134's full regen (2026-12-24, [[EPIC-025]]); specced as it is,
not measured.

## Acceptance criteria

- [ ] Reproduced (a store with an explicit collection name, a view over its type), or closed
- [ ] If real: the view reads the collection the store writes, with a test

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
