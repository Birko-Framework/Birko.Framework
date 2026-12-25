---
id: TASK-1019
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
related: [TASK-1008, TASK-860]
findings: []
pr: null
github-issue: null
jira-key: null
---

# The SQL WHERE .Date wrapper renders DATE(col) on every provider

## Context

Found by [[TASK-1008]]'s pass 2 (method calls, casts and string matching) on 2026-11-28; the user asked for it to be filed.

The WHERE-side `.Date` wrapper (`Birko.Data.SQL/SQL/DataBase.cs`, about line 1221) renders `DATE(col)` with no
dialect; `DATE` is not T-SQL. It is reached only when a column's `.Date` is compared with a value that does not evaluate
to a `DateTime`, and its constant arm (about line 1227) cannot be reached since TASK-860 refuses a non-column `.Date`
(rule 53).

## Acceptance criteria

- [x] Show whether the wrapper is reachable (a test, or a measurement that nothing reaches it).
- [x] Reachable: render it through the dialect as the SET `.Date` does (`CAST(… AS DATE)`, SQLite's form), red first
  on SQL Server. Unreachable: delete it. Either way the dead constant arm goes.

## Outcome (2026-12-25): unreachable, deleted

**Measured, live on SQL Server and on SQLite:** the two shapes that could reach the filter's `.Date` wrapper never get
there. `x.Opened.Date == x.Closed.Date` is refused before the condition parser ("comparing the .Date of a column with
another column has no portable SQL form"), and `days.Contains(x.Closed.Date)` is refused as a value-expression operand. A
`.Date` compared with a value is a half-open range on the raw column (TASK-860). So `DATE(column)`, no T-SQL function,
was unreachable, and its constant arm was dead.

**Fix (the criterion's unreachable branch):** both arms removed; a parameter-bound `.Date` reaching that point is refused
by name, so nothing can fall through to the generic member handling (rule 53).

**Pinned:** `Task1019DateColumnVersusColumnTests` (SQLite): both shapes refused, and a value comparison still answers
by range. Every SQL suite passes after the removal: Data.SQL 1294, SqLite 3419, live SQL Server 2856, MySQL 2818,
PostgreSQL 2802. Spec `filter-expression-translation` respecced.

## Human test plan

N/A — fully covered by automated tests.
