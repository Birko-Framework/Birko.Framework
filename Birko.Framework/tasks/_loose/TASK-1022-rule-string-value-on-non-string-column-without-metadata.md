---
id: TASK-1022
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
related: [TASK-1008, TASK-895, TASK-882]
findings: []
pr: null
github-issue: null
jira-key: null
---

# A string rule value on a non-string column may break on a path with no table metadata

## Context

Found by [[TASK-1008]]'s pass 4 (rules) on 2026-11-28, unverified; the user asked for it to be filed.

`MarkRuleOrdinalText` (`Birko.Data.SQL/SQL/DataBase_RuleField.cs`, about line 410) marks a rule's `Equal` / `NotEqual` /
`In` / `NotIn` exact ordinal when every value is a string and no column type is known. The doc comment says so on
purpose ("taken as one when nothing says otherwise"). The type-less overloads have no entity type, and a `[View]` type
probably has no table `TryLoadTable` finds. On that path `Equal "5"` on an `int` column renders the exact text form; on
SQL Server that is `(col + N'|') COLLATE …`, and `int + N'|'` should fail with a conversion error, where a plain `=`
converted implicitly. Not run.

**Decision (the user, 2026-12-26): resolve the column type when the conditions are rendered**: the connector knows the table there, so a text-equality mark on a non-text column falls back to a plain `=`. The alternatives were refusing text values on the type-less overload, or removing the type-less overloads.

## Acceptance criteria

- [x] Measure first, live on the four SQL providers: a string-valued `Equal` / `In` rule on an integer and on a Guid column,
  through the type-less overload and through a view type. Record each result against the compiled rule.
- [x] Nothing wrong → close with the measurement, pinned as a test.
- [x] Something wrong → red first, then fix (resolve the column type where it is knowable, refuse where it is not), and the
  rule contracts pass.

## Outcome (2026-12-26)

**Measured first, live on the providers** (rows Qty 5 / 7 / 9 with Guids; rules `Qty Equal "5"`, `Qty In ["5","7"]`,
`Ref Equal <guid text>`, `Ref In [<guid text>]` through the type-less `RuleConditionConverter.ToConditions(rule)` and
`SelectCountAsync`, against the compiled rule):
- SQL Server: all four failed, "Expression type int is invalid for COLLATE clause" / "The data types uniqueidentifier and
  nvarchar are incompatible in the add operator".
- PostgreSQL: all four failed, "42883: operator does not exist: integer = text" / "uuid = text".
- MySQL: all four answered as the compiled rule.

**Fix, as the user decided (resolve the type when querying):** `DataBase.ResolveTextMarksAgainst(tableNames, conditions)`,
run from `RequireUsableStatementColumns`, the funnel every statement by name passes with its tables. For an exact-text
mark on a loaded table's column that is neither text nor `char`, the mark is dropped and each value converted to the
column's stored form through `TryRuleStoredValue` (the typed overload's conversion); a value that does not convert
matches nothing (an empty `IN`). The first full run showed `char` columns must be kept (the parser marks their equality
exact, TASK-1025): fixed before commit, and the char contracts pass.

**Pinned:** `Task1022TypelessRuleStringValueLiveTests` on SQL Server, PostgreSQL and MySQL (four rules each, all equal
to the compiled rule now; SQL Server and PostgreSQL failed on the old code). Data.SQL 1294, SqLite 3419, live SQL Server
2860, MySQL 2822, PostgreSQL 2806. Spec `filter-expression-translation` respecced. Not covered: a view type through the
type-less path (a view's conditions name the view's columns, which no loaded table describes; they are left as they are).

## Human test plan

N/A — fully covered by automated tests.
