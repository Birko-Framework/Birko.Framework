---
id: TASK-898
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
# blocked: <reason> — set by /tasks block, never by hand; status stays as it is; /tasks unblock removes it
priority: P3
# assignee — one of: agent (default), unassigned, human, or an installed agent type's name; ai is read as agent, never written
assignee: agent
created: 2026-11-10
depends-on: [TASK-892]
blocks: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# SQL aggregates: leftovers after TASK-892

## Context

Found by TASK-892 (2026-11-10):
- **View decimal AVG on PostgreSQL, MySQL and SQL Server is refused**, including averages that terminate. Exact would
  need a view column made of two SQL columns (SUM and COUNT): reader ordinals, persistent DDL and ORDER BY.
- **Migrations' `ViewSqlGenerator` knows no provider**, so it renders the portable aggregate form: no SQLite decimal
  aggregates, no PostgreSQL float8 cast, decimal AVG not refused.
- Recorded: a double SUM/AVG depends on row order (SQLite and SQL Server 0.6 where LINQ gives 0.6000000000000001); an
  integral AVG whose sum exceeds 2^53 is summed as double; ordering by a store decimal AVG on servers uses the
  server's scale; TimescaleDB time buckets not measured.

**Decided by the user (2026-12-29):** build the exact decimal AVG in server views (PostgreSQL, MySQL, SQL Server), as the store aggregate does since TASK-892: a view column backed by SUM and COUNT, divided in C# decimal, through the view reader, the persistent DDL and the view ORDER BY.

## Acceptance criteria

- [x] Reproduce each (rule 54).
- [x] Exact decimal AVG in server views, or the refusal kept and recorded; the migrations generator renders through the
      provider's dialect (one producer); each recorded item fixed or kept with its reason.
- [x] Tests, red before each fix.

## Out of scope

- The SUM-of-nothing answer (TASK-886).

## Outcome (2026-12-29)

**(a) Exact decimal AVG in server views — built (the user's decision).** On PostgreSQL, MySQL and SQL Server a view's
decimal average (or an average into a decimal property) is one column holding the text `"sum|count"`
(`SqlValueFragmentDialect.ExactAverageText`: the `SUM` and the `COUNT` concatenated). `FunctionField.Read` divides it in C#
decimal (`TryExactAverage`; a count of 0 reads as no value), so the result is C#'s `Average`. One column keeps the view
reader's ordinals and the persistent DDL unchanged. An `ORDER BY` on it uses `ExactAverageOrderKey`, the server's own
division of the two parts (a persistent view uses its alias). SQLite keeps its exact `birko_decimal_avg`.
- Tests: `Task892AggregateTests`' pin inverted (`ViewAveragesDecimalsExactly` true everywhere), plus a negative-price row.
  `Task887GroupedViewReadTests`' pin inverted (`RefusesDecimalAverage` false everywhere).
- Split, fix removed: **30 of 860 failed**, which is 3 servers × (4 decimal-average cases × 2 view modes + the sorted case
  × 2 modes). The SQLite cases still passed: contract pins, not evidence. The sort key alone removed (PostgreSQL): exactly
  the 2 sorted cases failed.

**(b) Migrations `ViewSqlGenerator` — one producer.** TASK-907 and TASK-911 had already routed it through the connector's
dialect, and `ViewMigrationExtensions` always passes one. So with a connector it now also emits the exact average. Without
a connector, a decimal `SUM` / `AVG` / `MIN` / `MAX` (or an `AVG` into a decimal) is refused by name, as string MIN / MAX
and string group keys already were. A plain `AVG` answered in the server's scale, and SQLite holds a decimal as text.
No caller in the framework or in `Birko\Consumers` generates without a connector (grepped).
- Test: `Task898MigrationViewAverageTests`, live on all four providers. A migration creates a persistent view; the
  framework reads it back sorted descending (a non-terminating group, a negative one).
- Split, fix removed: **4 of 5 failed** (the 3 server views and the connector-less refusal); SQLite is a pin.

**(c) Recorded items**
- *An integral AVG whose sum exceeds 2^53 — fixed.* Measured on PostgreSQL: `AVG` over doubles averaged 2^53, 1, 1 to
  3.0023997515803305E15, where C# gives 3.0023997515803315E15. An integral average is now
  `(SUM(CAST(col AS BIGINT)) * 1.0E0 / NULLIF(COUNT(col), 0))` (PostgreSQL uses a `DOUBLE PRECISION` cast): the exact
  long sum, converted once, divided by the count, which is C#'s arithmetic. Store aggregates use the same producer.
  Group "a"'s `Big` in the shared rows now sums to 2^53 + 2. Split, only this change removed: **12 of 860 failed**
  ("Avg long as double" views, "Avg Big" store aggregates, on the servers; which ones varies, since a double sum depends
  on row order). Two rendering assertions updated (`Task887FunctionFieldTests`, `Task892AggregateRenderingTests`).
- *A double SUM / AVG depends on row order — kept.* Floating addition is not associative, and the server chooses the
  order; matching LINQ would mean fixing a row order inside the aggregate. The difference is in the last bits of a double
  (0.6 against 0.6000000000000001, measured by TASK-892).
- *Ordering by a decimal AVG uses the server's division — kept, narrowed.* The view sort key and the store's ORDER BY
  divide on the server (SQL Server keeps 6 decimals after a decimal division). So two averages equal at that scale can
  order apart from C#. The values read are exact.
- *TimescaleDB time buckets — closed by later work.* TASK-706, TASK-1147 and TASK-911 measured buckets live, and the
  aggregate inside a bucket comes from the PostgreSQL dialect (`TimescaleDBConnector : PostgreSQLConnector`), measured by
  the PostgreSQL suites.

Respec: `views-and-aggregation` (the decimal-average requirement plus a new scenario, the integral-average form) and
`migrations` (the connector-less decimal refusal); `filter-expression-translation` re-stamped (no contradiction).

## Human test plan

N/A — fully covered by automated tests.

## Implementation plan
