---
id: TASK-1025
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
# blocked: <reason> — set by /tasks block, never by hand; status stays as it is; /tasks unblock removes it
priority: P3
# assignee — one of: agent (default), unassigned, human, or an installed agent type's name; ai is read as agent, never written
assignee: agent
created: 2026-11-28
depends-on: []
blocks: []
related: [TASK-150, TASK-860]
findings: []
pr: null
github-issue: null
jira-key: null
---

# A SQL filter comparing a char column with a char is refused

## Context

Found by [[TASK-150]] on 2026-11-28, which mapped `char?`. C# compiles `x.Initial == 'h'` (a `char` or `char?` column)
as a comparison of both sides widened to `int` (`Convert(x.Initial, Int32?) == 104`). The SQL parser refuses a
conversion of a `char` to a number over the row (TASK-860: "a char or bool is no number in a column"), so the filter
throws `NotSupportedException` before anything runs. Loud, so no wrong answer, but a `char` column cannot be filtered
by its value at all, on any provider; `== null` works.

The column stores the character as one-character text, so the comparison can be translated exactly by undoing the
compiler's widening when the other side is a constant that is a `char` value (compare the column with the character as
text). Ordering comparisons (`<`, `>`) would compare text by the collation, unlike C#'s code-unit order, so they likely
stay refused.

## Acceptance criteria

- [ ] `x.C == 'h'`, `!=`, and a list `Contains` of chars match what C# matches on the four SQL providers (red first).
- [ ] An ordering comparison of a char column is translated exactly or still refused by name, decided and tested.

## Human test plan

N/A — fully covered by automated tests.
