---
id: TASK-1188
parent: EPIC-026
status: done
priority: P2
assignee: ai
created: 2027-01-02
depends-on: [TASK-1184]
blocks: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# InfluxDB opt-in layout: native Flux aggregation for the cases proven exact

## Context

EPIC-026, the user's decision at TASK-1184 (2027-01-02). At 1M points the store's in-memory aggregate takes 21.4 s and
native Flux 37 ms. TASK-906 removed native aggregation because, in the original layout, it answered otherwise than the
in-memory aggregate in 24 of 27 shapes. The rule here is that native runs only where a test proves the same answer, type
included; everything else keeps the in-memory path.

**Native when all of these hold:**
- the model declares the opt-in layout;
- there is no filter, time bucket, ordering, limit or offset;
- every group-by member is a declared tag;
- every aggregate is one of:
  - Count;
  - Sum or Avg of an `int` or `long` field;
  - Min or Max of an `int`, `long` or `double` field.

A `double` Sum or Avg is excluded: measured at TASK-1184, it differs in the last digits because addition order differs.

## Acceptance criteria

- [x] Those queries run as Flux on both stores and answer exactly as `AggregateHelper.LinqAggregate` over the same rows
      (values, types, group keys, the ungrouped answer over no rows), live
- [x] Every other query, including a `double` Sum, still answers in memory
- [x] Red with the native path's conversions or grouping broken

## Outcome (2027-01-02)

**Native aggregation where it answers the same.** `InfluxNativeAggregate.Plan` sends an opted-in model's aggregate to Flux
when it qualifies:
- no filter, time bucket, ordering, limit or offset;
- every group-by member is a declared tag;
- every aggregate is a Count (the `Guid` field, one per entity), the Sum or Avg of an `int` / `long` field, or the Min or
  Max of an `int` / `long` / `double` field.

There is one Flux query per function. Anything else answers `null`, and the store aggregates in memory as before. Both
stores take this path.

**`Assemble` reproduces `AggregateHelper.LinqAggregate` exactly:**
- Count as `int`;
- Sum in `AggregateMath.ResultType` (an `int` sum out of range throws, as the in-memory sum does);
- the Avg of an integer as the native sum divided by the native count as a `double`, as `Enumerable.Average` divides;
- Min and Max in the property's type;
- group keys typed as the tag property (enum, bool, Guid, string; null for a tag left off);
- a group with no value of a field answers Sum 0 in its type and Min, Max and Avg as null;
- an ungrouped query over no rows answers one row (TASK-886).

**Measured before deciding what "exact" allows.** Native `sum()` and `mean()` over non-integer doubles differed in the last
one or two digits in every group, because floating-point addition depends on order. So a `double` Sum or Avg stays in
memory, under the user's rule that native runs only where a test proves the same answer. Recorded in TASK-1184.

**Proof.** `Task1188InfluxNativeAggregateTests`:
- a unit test pinning which queries go native and which stay in memory (a `double` sum and avg, a filter, an ordering, a
  limit, a group by a field, a time bucket, the original layout);
- 6 live shapes on the async store and all of them on the sync store, comparing the native answer with the in-memory one
  over the store's own rows, values and type names included;
- the empty ungrouped row;
- the `double` sum still in memory;
- a store whose row read throws: native queries answer and in-memory ones throw, which proves the native path runs.

Each break below was applied alone and restored from a snapshot with `cmp`:

| Break | Tests failed (of 11) |
|---|---|
| Count as `long` | 4 |
| Sum not converted to its type | 3 |
| Avg divided as integers | 3 |
| group keys left as text | 4 |
| a missing tag keyed as "" | 4 |
| an empty Sum as null | 3 |
| the ungrouped empty row dropped | 1 |
| the async store's native branch off | 1 |
| the sync store's native branch off | 1 |
| a `double` Sum allowed natively | 3 |

**Regression:** `Birko.Data.InfluxDB.Tests` 149 of 149 live; ViewModel 5 of 5. Timing at 1M points (TASK-1184): 37 ms
native against 21.4 s in memory.

**Human test plan:** N/A — headless, covered by live tests.

## Human test plan

N/A — headless, covered by live tests.

Convention gate: clean; 2 pre-existing CS8629 in the stores (TASK-456) (generic + verify-birko-conventions)
