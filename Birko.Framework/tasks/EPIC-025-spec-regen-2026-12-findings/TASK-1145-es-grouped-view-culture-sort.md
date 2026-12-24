---
id: TASK-1145
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
priority: P3
assignee: ai
created: 2026-12-24
depends-on: []
blocks: []
findings: [SH-R1224-09]
pr: null
github-issue: null
jira-key: null
---

# An Elasticsearch grouped view sorts string keys by the process culture

## Context

Read from code: `ElasticSearchViewStore` orders grouped rows with `OrderByHelper.ApplyTo`, the default comparer, so string keys sort by culture, unlike TASK-909's ordinal row order for store aggregates, SQL views and the Cosmos grouped view.

Spec area: `views-and-aggregation`. Filed from TASK-1134's full regen (2026-12-24, [[EPIC-025]]); specced as it is,
not measured.

## Acceptance criteria

- [ ] Reproduced with keys whose culture and ordinal orders differ, or closed
- [ ] If real: ordinal, as the other backends, with a test

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
