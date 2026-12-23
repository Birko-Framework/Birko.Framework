---
id: TASK-1131
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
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

- [x] Reproduced with A matching and not matching, or closed
- [x] If real: the refusal happens before evaluation, whatever the data, in both engines, with a regression test

## Outcome (2026-12-23)

**Reproduced:** `A AND Name Like "a%b"` threw on rows where A held and returned NoMatch where it did not (the AND stopped at
A); an OR decided by its first child, and a Like inside a nested group, the same. `RuleEvaluator.Evaluate` now walks the
rule tree once before evaluating (`RefuseUnsupportedPatterns`) and refuses every enabled Like leaf with an interior `%`,
whatever the data; disabled rules are skipped, as the compiled rule skips them. The leaf's own check stays.

**Pinned:** `Task1131LikeRefusalIsNotDataDependentTests` (5): **3 fail on the old code** (AND decided early, OR decided
early, nested group); the compiled rule's agreement and the disabled-Like skip pass on both (contract pins). Birko.Rules
1262/1262. Spec `validation-and-rules` respecced (the group requirement, one scenario).

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
