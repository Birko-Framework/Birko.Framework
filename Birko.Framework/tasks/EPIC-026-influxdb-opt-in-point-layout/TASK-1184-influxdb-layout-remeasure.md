---
id: TASK-1184
parent: EPIC-026
status: done
priority: P2
assignee: ai
created: 2027-01-01
depends-on: [TASK-1183]
blocks: []
findings: []
---

# InfluxDB opt-in layout: re-measure through the store, and native Flux aggregation

## Context

EPIC-026. TASK-910 measured the two layouts through the raw client. This re-measures an opted-in model through the store
itself at 10k, 100k and 1M points (write, read all, read by id, aggregate, update and delete by id). It also re-measures
native Flux aggregation, TASK-908's question, which with few series may now beat reading everything.

## Acceptance criteria

- [x] The table recorded in this task, alongside TASK-910's
- [x] A decision on native Flux aggregation for opted-in models, from the numbers

## Measurement (2027-01-02, through the store)

`Task1184InfluxStoreMeasureTests`, gated on `BIRKO_INFLUX_MEASURE`; local InfluxDB 2 container, the async store, milliseconds.
Ten `Kind` values; "declared" is the opt-in layout (`[InfluxTimestamp] At`, `[InfluxTag] Kind`), "current" today's.
"Sum by Kind (store)" is `AggregateAsync`, which reads every row and aggregates in memory; "native" is the Flux
`group(columns: ["Kind"]) |> sum()` over the same points, and its answer equalled the store's in every run.

| points | layout | write | read all | read by id | sum by Kind (store) | native sum | update by id | delete by id |
|---|---|---|---|---|---|---|---|---|
| 10k | declared | 376 | 575 | 91 | 471 | 14 | 103 | 121 |
| 10k | current | 477 | 5,007 | 13 | 5,165 | — | 24 | 62 |
| 100k | declared | 2,191 | 3,285 | 899 | 2,094 | 27 | 803 | 840 |
| 100k | current | 3,136 | 137,572 | 200 | 123,869 | — | 9 | 976 |
| 1M | declared | 16,967 | 24,789 | 8,665 | 21,438 | 37 | 7,834 | 7,850 |

Today's layout at 1M was not rerun: TASK-910 measured its read at 451 s through the raw client, and the store only adds
mapping to that.

**Read against TASK-910 (raw client):**
- **The declared layout holds through the store.** Reading everything at 1M takes 24.8 s, where today's layout takes 7.5
  min at 1M and 2.3 min at 100k.
- **Finding one entity is its cost.** Read, update and delete by id scan the measurement for the id field: 8.7 / 7.8 / 7.9 s
  at 1M, against tens of milliseconds in today's layout.
- **The store's aggregate is reading everything plus a little:** 21.4 s at 1M.
- **Native Flux is 37 ms at 1M**, about 580 times faster, and gave the same answer. TASK-906 removed native aggregation
  because it answered wrongly in 24 of 27 shapes in today's layout, where an aggregate ran per series (one per entity) and
  grouped by fields. In the declared layout a group-by member can be a tag and the series are few, which is exactly the shape
  measured here.

**Decision (the user's, 2027-01-02):** build native Flux aggregation for opted-in models, limited to the cases a test proves
answer exactly as the in-memory aggregate does; every other query keeps the in-memory path. Built in TASK-1188.

**Measured before building (the same day), what "exactly" allows.** 20,000 points with random non-integer `double` values,
grouped by a tag: native `sum()` and `mean()` differed from the in-memory Sum and Avg in the last one or two digits in every
group (e.g. 845432.849352448 in memory against 845432.8493524505 natively), because floating-point addition depends on the
order of the values. So a `double` Sum or Avg stays in memory. Count, the Sum of an `int` or `long` (exact integer
arithmetic), the Avg of an `int` or `long` (a native sum and count, divided as the in-memory aggregate divides) and the Min
or Max of an `int`, `long` or `double` (a value picked, not computed) can be native.

## Outcome (2027-01-02)

The table is recorded above, beside TASK-910's. The user decided on native Flux aggregation for opted-in models, limited
to the cases a test proves exact. A measurement narrowed those cases: a `double` Sum or Avg differs natively in the last
digits, so it stays in memory. The build is TASK-1188.

Measurement only; `Task1184InfluxStoreMeasureTests` is gated on `BIRKO_INFLUX_MEASURE`.

## Human test plan

N/A — a measurement.

Convention gate skipped: a measurement and a decision recorded in the task file; no production code changed
