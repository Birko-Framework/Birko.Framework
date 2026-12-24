---
id: TASK-1021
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
related: [TASK-1008, TASK-863, TASK-860]
findings: []
pr: null
github-issue: null
jira-key: null
---

# A boolean compared with a boolean in a SQL SET value may not answer what C# answers

## Context

Found by [[TASK-1008]]'s pass 3 (booleans and parameters) on 2026-11-28, unverified; the user asked for it to be filed.

TASK-863 rewrites a boolean compared with a boolean (`e == false` → `!e`, `x.Opt.Value` → `x.Opt == true`) before
the condition parser sees a filter (`RewriteBooleanComparisons`, `Birko.Data.SQL/SQL/DataBase.cs` about line 617). The
SET value path does not run it: `SetValueOperator` (about line 502) renders a bool `==` / `!=` as a plain `=` / `<>`.
So `Compute(x => x.Flag, x => x.Score.HasValue == false)`, or a nullable bool compared with a constant, may store a
value C# would not, or fail on a provider that cannot compare a predicate with `=` (SQL Server). Not measured.

## Acceptance criteria

- [x] Measure first, live on the four SQL providers: the TASK-863 shapes (`tests/Shared/StoreContract/BoolComparisonContract.cs`)
  used as a SET value, each against C#. Record the result.
- [x] Nothing wrong → close with the measurement and pin it as a test (rule 54: a hypothesis falsified, not adopted).
- [x] Something wrong → red first, then fix (the same rewrite in SET position, or a refusal), and the contract passes.

## Outcome (2026-12-24)

**Measured first, live on the four providers** (the first criterion). `Compute` refuses a conditional, so the only way a
boolean reaches the SET value parser is the connectors' public expression `Update<T, P>(table, { column: value })`. With
each of the shared bool-comparison contract's 82 shapes as `SET Flag = shape`, compared with C# over the seeded rows:
**26 wrong on SQLite and PostgreSQL, 27 on MySQL, 45 on SQL Server** (wrong values or server errors): nullable bools
compared with a constant (`Opt == true`), comparisons compared with a constant (`(Score == 5) == false`), lifted
comparisons, `??`; and a string equality matched `ABC` on MySQL and SQL Server. The SET path renders a boolean as
written, without the filter path's TASK-863 / TASK-859 / TASK-873 rewrites.

**Fix: a refusal**, which the criteria allow. `DataBase.RequirePlainBooleanSetValue`, called by the sync and async
expression `Update`: a `bool` / `bool?` SET value is accepted when it is a column of the row or holds no row reference,
and any other boolean is refused with `NotSupportedException` naming it. A correct translation (CASE WHEN over the
filter path's two-valued rendering, with a per-provider boolean literal) was the alternative; no caller in the
framework or the consumers passes a boolean expression to this API, so the refusal costs nothing in use and leaves no
wrong answer.

**Pinned:** the shared `BoolComparisonContract` gains `…as_a_SET_value_stores_what_CSharp_computes` (82 shapes) and
`…string_equality_as_a_SET_value_is_exact`, each passing when the value is right or refused: they failed as above on the
old code and pass on all four now (250 per provider). Data.SQL 1288, SqLite 3418, live SQL Server 2856, MySQL 2818,
PostgreSQL 2802. Spec `filter-expression-translation` gains the requirement.

## Human test plan

N/A — fully covered by automated tests.
