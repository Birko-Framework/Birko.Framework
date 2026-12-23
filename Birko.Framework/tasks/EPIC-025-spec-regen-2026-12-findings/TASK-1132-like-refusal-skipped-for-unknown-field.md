---
id: TASK-1132
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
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

- [x] Reproduced, or closed
- [x] If real: both engines answer an interior-% Like on an unknown field the same way, with a test

## Outcome (2026-12-23)

**Real.** `Like "a%b"` on a field the model does not have: the in-memory engine refuses it (`NotSupportedException`,
TASK-1131 checks every Like first), while the compiled rule (`RuleExpressionConverter`) answered match-nothing, because
`BuildLeafExpression` returned the unevaluable leaf for the unknown field before `BuildLike` parsed the pattern. (The SQL
rule translator refuses an unknown field outright, so it never answered silently.)

**Fix:** the compiled rule parses a Like pattern (`RuleLikePattern.Parse`) before resolving the field. A good pattern
on an unknown field still matches nothing.

**Pinned:** `Task1132LikeRefusalOnUnknownFieldTests`: `The_compiled_rule_refuses_it_too` fails on the old code; the
in-memory refusal and the good-pattern case are contract pins. Rules 1265/1265; all 73 non-live suites importing
Birko.Rules pass. Spec `validation-and-rules` respecced.

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
