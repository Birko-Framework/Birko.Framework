---
id: TASK-913
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
# blocked: <reason> — set by /tasks block, never by hand; status stays as it is; /tasks unblock removes it
priority: P3
# assignee — one of: agent (default), unassigned, human, or an installed agent type's name; ai is read as agent, never written
assignee: agent
created: 2026-11-11
depends-on: [TASK-911]
blocks: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# SQL GROUP BY leftovers after TASK-911

## Context

Found by TASK-911 (2026-11-11):
- **Cost on SQL Server:** an exact string GROUP BY on an indexed key went 17–20 ms → 158–183 ms (100k rows); for columns
  bounded below 4000 characters the form without the `NVARCHAR(MAX)` cast measured 45–58 ms (the cast is needed only when
  a value can reach 4000 characters).
- **`char` group keys** follow the collation on SQL Server and MySQL (`'a'` with `'A'`); only `string` was in scope.
- **TimescaleDB continuous aggregates** (`Birko.Data.Migrations.TimescaleDB`) group by caller-given columns with a plain
  GROUP BY; they merge only under a non-deterministic collation.
- `TimeIntervalParser` refuses `"1h"` with "is not a positive interval", which reads as a value error, not a syntax one.

## Acceptance criteria

- [x] Measure each (rule 54).
- [x] Fix, refuse by name or record; tests red before.

## Out of scope

- String GROUP BY on `string` columns (TASK-911, done).

## Outcome (2026-12-26), item by item

1. **`char` group keys:** fixed. Measured live: an aggregate grouped by a `char` column over `'a'`, `'A'`, `'a'` answered
   one group `(a, 7)` on SQL Server (and on MySQL), where C# makes `(A, 2)`, `(a, 5)`. The store aggregate
   (`AbstractConnectorBase`'s group-by) and the view engine (`View.IsStringGroupKey`, `IsStringAggregateRowKey`, through the
   new `View.IsTextType`) now treat a `char` like a `string`: grouped by its exact form, ordered ordinally. Pinned by
   `Task913CharGroupKeyLiveTests` on SQL Server and MySQL (failing on the old code on SQL Server, measured).
2. **`TimeIntervalParser`'s "1h" message:** fixed. `TimeIntervalParser.Refusal`, the one producer for the five places that
   refused an unreadable interval (SQL, LINQ, MongoDB, Elasticsearch, Cosmos DB), names both readable forms
   (`"01:00:00"`, `"1 hour"`). Pinned by `Task913TimeIntervalRefusalTests`.
3. **SQL Server's cost of the exact GROUP BY:** recorded, unchanged. The `NVARCHAR(MAX)` cast costs about 9x on an indexed
   key (17–20 ms to 158–183 ms, 100k rows); a form without it for columns bounded below 4000 characters measured 45–58 ms.
   A performance change, not a correctness one; it can be its own task if wanted.
4. **TimescaleDB continuous aggregates:** recorded. They group by caller-given columns with a plain GROUP BY and merge
   only under a non-deterministic collation.

Suites: InMemory 539, Data.SQL 1294, SqLite 3419, SQL.Views 4058, live SQL Server 2861, MySQL 2823, PostgreSQL 2806;
MongoDB, Elasticsearch, Cosmos DB build. Spec `views-and-aggregation` respecced.

## Human test plan

N/A — fully covered by automated tests.

## Implementation plan

## Correction (2026-12-27)

CI on `f2744273` failed one Cosmos DB live test: `Task885AggregateLiveTests` still asserted the old message
(`*'bogus' is not a positive interval*`). The pre-change grep listed the file, but its message assertion was missed; the
spec scenario quoting the `'fortnightly'` refusal was missed the same way. Both now read the new text; Cosmos DB passes
695/695 live. The same run's two EventBus failures (`DistributedEventBus*`) did not reproduce locally (147/147) and touch
nothing this task changed.
