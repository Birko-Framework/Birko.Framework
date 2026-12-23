---
id: TASK-1131
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
priority: P2
assignee: ai
created: 2026-12-23
depends-on: []
blocks: []
findings: [SH-R1223-09]
pr: null
github-issue: null
jira-key: null
---

# The in-memory rule engine refuses an interior-% Like only when the data reaches it

## Context

Read from code: `RuleEvaluator` groups short-circuit, so in `A AND Name Like "a%b"` the interior-% refusal throws only when A matches. `RuleExpressionConverter` builds every child and always throws, and `RuleLikePattern`'s doc promises the refusal "whatever the data". One rule, two answers, depending on the rows.

Spec area: `validation-and-rules`. Filed from the 2026-12-23 spec regen ([[EPIC-025]]).

## Acceptance criteria

- [ ] Reproduced with A matching and not matching, or closed
- [ ] If real: the refusal happens before evaluation, whatever the data, in both engines, with a regression test

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
