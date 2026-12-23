---
id: TASK-1132
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
priority: P3
assignee: ai
created: 2026-12-23
depends-on: []
blocks: []
findings: [SH-R1223-10]
pr: null
github-issue: null
jira-key: null
---

# RuleExpressionConverter does not refuse an interior-% Like on a field that names no property

## Context

Read from code: `BuildLeafExpression` returns match-nothing for an unknown field before `BuildLike` parses the pattern, while `RuleEvaluator` refuses the pattern first. The same rule throws in memory and matches nothing as a store filter.

Spec area: `validation-and-rules`. Filed from the 2026-12-23 spec regen ([[EPIC-025]]).

## Acceptance criteria

- [ ] Reproduced, or closed
- [ ] If real: both engines answer an interior-% Like on an unknown field the same way, with a test

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
