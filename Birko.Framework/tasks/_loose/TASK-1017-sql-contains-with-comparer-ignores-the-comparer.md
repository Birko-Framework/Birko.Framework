---
id: TASK-1017
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
# blocked: <reason> — set by /tasks block, never by hand; status stays as it is; /tasks unblock removes it
priority: P2
# assignee — one of: agent (default), unassigned, human, or an installed agent type's name; ai is read as agent, never written
assignee: agent
created: 2026-11-28
depends-on: []
blocks: []
related: [TASK-1008, TASK-873, TASK-869]
findings: []
pr: null
github-issue: null
jira-key: null
---

# A SQL Contains with a StringComparer ignores the comparer and matches case-sensitively

## Context

Found by [[TASK-1008]]'s pass 2 (method calls, casts and string matching) on 2026-11-28; the user asked for it to be filed.

`names.Contains(x.Name, StringComparer.OrdinalIgnoreCase)` in a SQL filter: `IsNonOperandArgument`
(`Birko.Data.SQL/SQL/DataBase.cs`, about line 1317) skips the comparer, then `MarkOrdinalText` (about line 2259) marks
the string `IN` exact ordinal (TASK-873). So the list matches case-sensitively where C# does not: `"ALPHA"` is not
matched by `"alpha"`. Reads return too few rows, and a filtered Update or Delete touches too few, with no exception.
The comment on `IsNonOperandArgument` still says the comparer's semantics are delegated to the column collation,
which stopped being true at TASK-873. The only test (`tests/Birko.Data.SQL.Tests/Connectors/EnumParameterBindingTests.cs`,
`ContainsWithExplicitComparer_StillTranslatesToInOverTheColumn`) checks that an `IN` is produced, not which rows match.

## Acceptance criteria

- [x] Red first, live on the four SQL providers: `Contains(x.Name, StringComparer.OrdinalIgnoreCase)` returns the rows
  C# returns (measure the miss before the fix).
- [x] `StringComparer.Ordinal` is the exact `IN`; `OrdinalIgnoreCase` is translated exactly (as TASK-869's
  `OrdinalIgnoreCase` string calls are) or refused; any other comparer (culture, custom) is refused with
  `NotSupportedException` naming it.
- [x] The `IsNonOperandArgument` comment and the existing test say what the code does.

## Implementation plan

1. Shapes in the shared `StringEqualityContract` (read, count, filtered update, filtered delete against C#, on all four
   providers): `OrdinalIgnoreCase` lists over a column, a nullable column with and without a null value, negated, a
   1503-value list; `Ordinal`; and culture / custom comparers in the refused set. Red first on all four.
2. `DataBase.ApplyContainsComparer`: read the comparer onto `Condition.Comparison` before TASK-873's ordinal default.
3. `InConditionStrategy`: `OrdinalIgnoreCase` renders one `StringMatch(TextEqual, …)` per value (TASK-869's exact form).
4. `InListChunkPlanner`: split such a list past the limit, deduplicated ignoring case; a past-limit shape in
   `StringEqualityLeftoversContract`.
5. The old parser test and the `IsNonOperandArgument` comment; docs; Recent Updates.

## Evidence 2026-11-28

- **Red first, live on all four** (10 new contract cases each): every `OrdinalIgnoreCase` shape read/counted/updated/deleted
  the wrong rows (SQLite, PostgreSQL, SQL Server 7 of 7; MySQL 6 of 7, one matched by its case-insensitive collation),
  and the three culture / custom comparers were not refused. `Ordinal` already passed.
- **Green:** `StringEqualityContract` 154/154 on SQLite, PostgreSQL, MySQL and SQL Server; `StringEqualityLeftoversContract`
  70/70 on all four (two new past-limit `OrdinalIgnoreCase` shapes, with an increment that would show a row matched by two
  chunks). Proved the planner change: with plain deduplication rows were read up to 4 times.
- **Found on the way:** a flat OR of 1503 matches passed SQLite's expression depth of 1000 ("Expression tree is too
  large"); the terms are OR-ed as a balanced tree.
- **Parser test** renamed `ContainsWithExplicitComparer_TranslatesToInOverTheColumnCarryingTheComparison` and asserts the
  comparison; `Birko.Data.SQL.Tests` 1268.
- **Regression:** SQLite 3234, Views 4051, OAuth StoreFactory 264 (live, nine backends) and the 18 other SQL suites pass;
  live PostgreSQL 2642, MySQL 2664, SQL Server 2698. Solution, DraCode.Birko and Symbio.Birko build.
- **Not regenerated:** `docs/specs/filter-expression-translation.md` still states the old behaviour for this case (its
  pass 2 is where it was found); the next scoped `/specs regen` picks it up.

## Human test plan

N/A — fully covered by automated tests.
