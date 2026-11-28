---
id: TASK-1014
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
# blocked: <reason> — set by /tasks block, never by hand; status stays as it is; /tasks unblock removes it
priority: P3
# assignee — one of: agent (default), unassigned, human, or an installed agent type's name; ai is read as agent, never written
assignee: agent
created: 2026-11-28
depends-on: []
blocks: []
related: [TASK-1008, TASK-1012, TASK-1002]
findings: []
pr: null
github-issue: null
jira-key: null
---

# The SQL parser's parse-time constant comparison drops an enclosing NOT

## Context

Found by [[TASK-1008]]'s pass 1 (NULL semantics) on 2026-11-28; the user asked for it to be filed.

`DataBase.ParseConditionExpression` (`Birko.Data.SQL/SQL/DataBase.cs`, about line 790) evaluates a binary comparison
neither side of which references the lambda parameter. A `true` result returns `Array.Empty` (no condition, every row)
whatever the `parent` carries, so it is not routed through `AlwaysTrue(parent)`, the TASK-1012 fix for the same shape.
At top level, `!(<parameter-free comparison>)` would read every row; inside AND/OR, `IsConstantBoolCondition` now
catches it.

It looks unreachable: `ExpressionNormalizer` funcletizes every parameter-free subtree at the lambda boundary before the
parser runs. But a second copy of a rule is the drift rule 53 describes, and the TASK-1002 corpus would not see it if
the normalizer ever stopped folding a shape.

## Acceptance criteria

- [x] Show whether the branch is reachable: a test that reaches it, or a measurement that nothing does.
- [x] Reachable → red first, then route the `true` result through `AlwaysTrue(parent)`. Unreachable → delete the
  branch (rule 53), with the corpus still green.
- [x] The TASK-1002 corpus and `AlwaysFalseGroupContract` pass.

## Evidence 2026-11-28

- **Reachable:** `DataBase.ParseConditionExpression` is public and takes any `Expression`; one that is not a lambda
  skips the normalizer, so a parameter-free comparison reaches the branch. The stores always pass a lambda, which is
  folded first (pinned).
- **Red** (`Birko.Data.SQL.Tests/Task1014ConstantComparisonNotTests`): `!(1 == 1)` parsed to no condition (every row),
  and `WouldTargetEveryRow` called it a whole-table write; 2 of 6 failed, the other four (`!(1 == 2)`, the two plain
  constants, the lambda pin) passed both ways.
- **Fix:** the `true` result goes through `AlwaysTrue(parent)`, as TASK-1012 did for the other constant branches.
- **Green:** 6/6; `Birko.Data.SQL.Tests` 1274 (the TASK-1002 corpus); SQLite 3242; `AlwaysFalseGroupContract` live on
  PostgreSQL, MySQL and SQL Server, 175 each.

## Human test plan

N/A — fully covered by automated tests.
