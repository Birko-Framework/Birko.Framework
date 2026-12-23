---
id: TASK-1133
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
priority: P2
assignee: ai
created: 2026-12-23
depends-on: []
blocks: []
findings: [SH-R1223-11]
pr: null
github-issue: null
jira-key: null
---

# A rule's text value against a number field is read by Convert.ChangeType, so "5.0" or "1e3" no longer matches

## Context

Read from code, after TASK-895: text against a numeric field goes through `Convert.ChangeType`, so `Qty Equal "5.0"` or `"1e3"` on an int field gives no answer (false, negated or not) where it used to match; the other direction (a numeric string field against a number) is still parsed as before, so the two directions read text differently.

Spec area: `validation-and-rules`. Filed from the 2026-12-23 spec regen ([[EPIC-025]]).

## Acceptance criteria

- [ ] Reproduced in both directions, or closed
- [ ] If real: decide whether "5.0" equals 5 (record it), make both directions read text alike, with tests

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
