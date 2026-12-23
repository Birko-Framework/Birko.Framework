---
id: TASK-1133
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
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

- [x] Reproduced in both directions, or closed
- [x] If real: decide whether "5.0" equals 5 (record it), make both directions read text alike, with tests

## Outcome (2026-12-23)

**Measured first, and wider than filed.** Both engines, the same rows: an `int` field against `"5.0"`, `"1e3"` or `"5,0"`
matched nothing in either (a `decimal` field matched `"5.0"`); a **text** field `"5.0"` or `"1e3"` against the number 5 or
1000 **matched in the in-memory engine and not in the store filter**: the engines disagreed on one rule and one row.

**The user's decision: strict, by the field's type.** A rule's value converts exactly to the field's type, and a text field
compares the value's invariant text exactly; text is never read as a number. The store filter already behaved so, so only
the in-memory engine changed (`ComparisonHelper`): `TryAlign` turns a non-text value into text for a text field, through
the same `RuleValueConverter` the store filter uses, and `TryNumeric` no longer parses text. Numeric text against a number
field stays as it was ("5.0" is not an `int`).

**Pinned:** `Task1133TextAgainstNumberIsStrictTests` (13 cases, both engines must agree): **5 fail on the old code** (the
text-field cases, where the in-memory engine said yes and the store no); 8 pass on both (contract pins). Birko.Rules 1244 +
13, and every caller of the in-memory engine: Data.Patterns 168, Data.SQL 1288, Data.SQL.SqLite 3322, EventBus 147,
Validation 140. Spec `validation-and-rules` respecced (the requirement on numeric promotion; the scenario "Numeric-looking
string is promoted" replaced, its behaviour gone).

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
