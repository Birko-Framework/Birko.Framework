---
id: TASK-515
parent: null
feature: null
status: done
priority: P3
assignee: ai
created: 2026-10-04
depends-on: [TASK-513]
blocks: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# SQLite accepts a declared decimal precision / scale and does nothing with it

## Context

Found by the TASK-513 close gate (conventions pass, rule 55: *"a builder … must honour a declaration or refuse it,
never accept one and do nothing"*, and rule 29: *"the opt-in promises only what the weakest provider can keep"*).

`[PrecisionField]` / `[ScaleField]` (or `HasPrecision(..).HasScale(..)`) on a `decimal` reach the column on MySQL,
SQL Server and PostgreSQL — `DECIMAL(22,6)` rounds `1.2345678` to `1.234568`, and a value past the precision is
refused. On SQLite they never did anything: before TASK-513 they rendered `NUMERIC(p,s)`, whose precision and scale
SQLite ignores (measured: stored as a float); since TASK-513 every decimal is `TEXT COLLATE BIRKO_DECIMAL` and they
are not rendered at all. So the same model stores `1.2345678` on SQLite and `1.234568` elsewhere, and nothing says so
except `Birko.Data.Stores/README.md`'s caveat.

Not a regression of TASK-513 — the gap is as old as the SQLite provider — but TASK-513 made the decimal path exact,
which makes the remaining difference the only one left.

**Decided by the user (2026-12-28):** SQLite rounds to the declared scale and refuses a value past the declared
precision, like the servers, on every write path (one producer).

## Acceptance criteria

- [x] Decide, with the owner: round to the declared scale on write (matching MySQL/SQL Server), refuse a value past
      the declaration, or keep the gap documented — on measurements of what each other provider does with an
      over-scale and an over-precision value
- [x] If enforced: one producer for the rule, applied on every write path (insert, update, `PropertyUpdate` Set and
      Increment), with a test per path that fails without it
- [x] If kept: the declaration's own documentation says SQLite does not enforce it

## Out of scope

- The storage type itself — TASK-513
- View aggregates — TASK-514

## Outcome (2026-12-28)

**Decision (the user):** SQLite applies a declared precision / scale as the servers do.

**Measured first (rule 54), PostgreSQL 16, MySQL 8.4, SQL Server 2022:** all three round half away from zero
(`1.2345665` → `1.234567`, `-1.2345665` → `-1.234567`, `1.2345675` → `1.234568`) and refuse a value whose rounded
magnitude reaches 10^(p − s) (`12345678901234567` in `DECIMAL(22,6)`: "numeric field overflow", 1264, 8115).

**Fix: one producer, `SqLiteDecimal.Fit(value, precision, scale)`,** used by two connector hooks:
- `FitStoredValue(field, stored)` (base: unchanged) for values bound from C#: entity inserts and updates (single and
  bulk, sync and async, including SQLite's own bulk paths), the dictionary update, the object-valued `Update<T,P>`, and a
  `PropertyUpdate` `Set`. A misfit throws `OverflowException` naming the column and declaration; nothing is written.
- `FitStoredExpression(field, sql)` for values computed in SQL: `Increment`, a computed set, and the connector's
  expression `Update<T,P>`, wrapped in the new SQL function `birko_decimal_fit(x, p, s)` (registered with the other
  decimal functions); a misfit fails the statement.

A partial declaration takes the framework default for the other half (22, 6), as `BoundedDecimalType` does on the servers;
an undeclared decimal stays lossless, as on PostgreSQL. The servers are unchanged (they apply the declaration themselves).

**Tests:** `Task515DecimalDeclarationTests` (7): rounding cases incl. negatives and the largest value that fits; refusal for
single and bulk create; every write path (model, bulk, Set, Increment, Compute, Action, dictionary). **Revert-and-split:**
with SQLite's two overrides switched off, 7/7 fail. The full run also found two paths my first version missed
(the connector's expression and object `Update<T,P>`, caught by `TranslationLeftoversContract`'s division-in-SET case);
fixed. **Inverted pins (rule 56):** `SqLiteDecimalStorageEndToEndTests` wrote extreme values into a `DECIMAL(22,6)` column
and expected them back unchanged; they now expect the rounded value or the refusal.

**Recorded, not changed:** the object-valued `Update<T,P>(… IDictionary<Expression, object> …)` binds the raw value, not the
field's stored form (`ToStoredValue`), unlike the dictionary update since TASK-1123; a TimeSpan or `[UtcField]` there would
be bound raw. Not in scope here.

Suites: SqLite 3583, Data.SQL 1294, SQL.Views 4122, live SQL Server 3010, MySQL 2972, PostgreSQL 2955. README caveat and
spec bulk-filter-operations updated.

## Human test plan

N/A — fully covered by automated tests.

## Implementation plan

_Populated by `/tasks plan TASK-515` — leave empty until then._
