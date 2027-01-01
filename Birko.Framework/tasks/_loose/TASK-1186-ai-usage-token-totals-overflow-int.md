---
id: TASK-1186
parent: null
status: done
priority: P2
assignee: ai
created: 2027-01-01
depends-on: []
blocks: []
findings: [FIELD-DRACODE-413]
---

# AI usage: token totals overflow an int, so budget checks throw before every model call

## Context

Reported by the DraCode session on 2027-01-01 (its TASK-413). Reproduced there on SQLite: two usage records of 1,500,000,000
tokens in one month with `MonthlyBudgetUsd` set. `CostTrackingService.CheckBudgetAsync` then throws `OverflowException`:
"COALESCE(SUM(TotalTokens), 0) answered 3000000000, which is out of range for aggregate 'tokens'" (TASK-887's check).

**Why.** `StoreUsageRepository` sums tokens together with cost in every total (`Totals`), and
`UsageRecordModel.TotalTokens` is `int`. So any single total past 2,147,483,647 tokens (a day, a month, a project's
whole life) is refused. That includes the spend-only calls `GetTotalSpendAsync`, `GetProjectSpendAsync`,
`GetTaskSpendAsync` and `GetSpendByProjectAsync`. `TrackedLlmProvider` calls `CheckBudgetAsync` before every model call,
so with a budget set for that window every call it covers throws.

**Suggested by DraCode.**
- Sum tokens as `long` on every backend.
- `TotalTokens` becomes `long` on `ProviderUsageSummary`, `ProviderProjectUsageSummary` and `ProjectUsageSummary`
  (`GetValue<long>`).
- Possibly leave the token sum out of the spend-only queries.
- A single record may stay `int` if the aggregate widens.
- An existing `AiUsageRecords` table must keep working without a manual migration, or the migration is stated.

DraCode already adds these totals up as `long`.

## Acceptance criteria

- [x] Reproduced first: a failing test with totals past `int.MaxValue` (SQLite, and the other providers the repository
      runs on)
- [x] The totals are summed and returned as `long`; the spend-only queries answer without an overflow
- [x] An existing `AiUsageRecords` table keeps working with no manual migration (or the migration is recorded)
- [x] The test red with the int sum restored
- [x] DraCode told the commit

## Outcome (2027-01-01)

**The defect.** Every usage total sums the `TotalTokens` column, and a sum is read in its column's type. With an `int`
column, any total past `int.MaxValue` was refused (`OverflowException`, TASK-887's exact-conversion rule). That includes
`GetTotalSpendAsync`, which sums tokens beside cost, so once a month passed about 2.1 billion tokens, every
`CheckBudgetAsync` threw, and with it every tracked model call.

**The fix (breaking type change, the user's standing choice for DraCode's request):**
- `UsageRecordModel.TotalTokens` is now `long`.
- The three summaries' `TotalTokens` are now `long` (`ProviderUsageSummary`, `ProviderProjectUsageSummary`,
  `ProjectUsageSummary`).
- The repository reads the sums as `long`.
- One record (`UsageRecordEntity.TotalTokens`) stays `int`, because a single call's tokens fit. `ToEntity` narrows with
  `checked`, so a stored row past an `int` is refused, never wrapped to a negative count.

**Existing tables, measured on the live servers:**
- PostgreSQL widens `SUM(int)` to `bigint`.
- MySQL returns a decimal.
- SQLite stores `INTEGER` as 64-bit. A table created by the old model keeps working with no migration; a test builds that
  table with the old model.
- SQL Server overflows: `SUM` over an `int` is Msg 8115. An existing SQL Server table needs
  `ALTER TABLE [AiUsageRecords] ALTER COLUMN [TotalTokens] BIGINT NOT NULL`. This is recorded in the project `CLAUDE.md`,
  the spec and Recent Updates.

**Proof:**
- `Token_totals_past_int_max_are_counted_and_the_budget_check_answers` runs on InMemory and SQLite.
- `A_table_created_by_the_old_model_keeps_working_with_no_migration` runs on SQLite.
- `A_stored_record_past_int_max_is_refused_when_read_not_wrapped` runs on InMemory and SQLite.
- Putting the column back to `int` fails 3 of 3. Making the narrowing `unchecked` fails 2 of 2.

**Regression:**
- `Birko.AI.Resilience.Data.Tests` 43 of 43.
- `Birko.AI.Resilience.Tests` 27 of 27.
- DraCode's `DraCode.KoboldLair.Server` builds against the working tree. Its call sites already summed as `(long)`, and
  the casts are now redundant.

**Human test plan:** N/A — headless, covered by tests.

## Human test plan

N/A — headless; DraCode re-tests its TASK-413 against the commit.

Convention gate: 1 finding (check 5: the checked narrowing untested), resolved here with a test (generic + verify-birko-conventions)
