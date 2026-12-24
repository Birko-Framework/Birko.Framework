---
id: TASK-1018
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
related: [TASK-1008, TASK-873]
findings: []
pr: null
github-issue: null
jira-key: null
---

# A string comparison inside a SQL CASE WHEN follows the collation

## Context

Found by [[TASK-1008]]'s pass 2 (method calls, casts and string matching) on 2026-11-28; the user asked for it to be filed.

`RenderBoolFragment` (`Birko.Data.SQL/SQL/DataBase.cs`, about line 1959) renders a string comparison in a CASE WHEN
test (a conditional in a value fragment or SET) as a plain `=`, which follows the column collation. Everywhere else a
string `==` is exact since TASK-873, so `x.Code == "abc" ? 1 : 0` can pick the branch C# would not (on SQL Server
`ABC` and `abc ` match).

## Acceptance criteria

- [x] Red first, live: a conditional whose test compares strings answers what C# answers on the four providers.
- [x] The test goes through the provider's exact text equality, as a WHERE equality does.

## Outcome (2026-12-24)

**Real, reproduced live:** `CountAsync(x => (x.Label == "abc" ? 1 : 0) == 1)` over `abc`, `ABC`, `abc ` counted **3** on
SQL Server 2022 and **2** on MySQL 8.4 (C#: 1). `RenderBoolFragment` rendered the CASE WHEN test as a plain `=`, which
follows the column collation.

**Fix:** a `==` / `!=` of two strings in a CASE test goes through `SqlValueFragmentDialect.OrdinalTextEquality` (the
row-read form; both operands are columns or inlined constants), the producer a WHERE string equality uses since
TASK-873, so the collation term stays in front for the index and the exact term decides.

**Pinned:** `Task1018CaseWhenStringEqualityLiveTests` on SQL Server and MySQL, each failing on the old code (3 and 2
rows). PostgreSQL and SQLite compare text exactly already, so their answer did not change (their full suites pass).
Data.SQL 1288, Providers 73, SqLite 3334, live SQL Server 2772, MySQL 2734, PostgreSQL 2718. Spec
`filter-expression-translation` respecced.

**Correction (2026-12-24, TASK-1021):** the fix above covers the filter's CASE WHEN. A string equality as an update's
SET value goes through the SET value parser, not `RenderBoolFragment`, and matched `ABC` there too on MySQL and SQL
Server (measured at TASK-1021); TASK-1021 refuses a computed boolean SET value, that equality included.

## Human test plan

N/A — fully covered by automated tests.
