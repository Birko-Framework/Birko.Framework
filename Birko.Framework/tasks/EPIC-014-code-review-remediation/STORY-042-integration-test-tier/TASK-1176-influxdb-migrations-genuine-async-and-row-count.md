---
id: TASK-1176
parent: STORY-042
status: done
priority: P3
assignee: ai
created: 2027-01-01
depends-on: []
blocks: []
findings: [CR-M108, CR-M109]
---

# InfluxDB migrations: genuinely async, and a row count that counts rows

## Context

STORY-042 cluster 2, re-checked 2027-01-01; both findings still hold.

- **CR-M108.** `Birko.Data.Migrations.InfluxDB` still blocks on the async SDK in 15 places
  (`.GetAwaiter().GetResult()`, or an "async" method returning `Task.FromResult` over the sync one).
- **CR-M109.** `InfluxDBDataMigrator.CountDocuments` runs `range |> count() |> group() |> sum()`. `count()` counts per
  field, so a measurement with several fields is counted once per field: points times fields, not points. The same
  pipeline is in `InfluxDBStore` / `AsyncInfluxDBStore` (`|> count()`); check whether they share the defect.

## Acceptance criteria

- [x] Measured first, live (InfluxDB 2.x, `BIRKO_INFLUX_HOST`): the count of a two-field measurement, before any change
- [x] The count returns points (one `_field`, or a pivot), in the migrator and the stores if they share it; the live test
      is red with the old pipeline
- [x] The migrations surface awaits the SDK; no `GetAwaiter().GetResult()` or `Task.FromResult` wrapper left, and the
      sync surface does the blocking at one place, if it must exist
- [x] `Birko.Data.Migrations.InfluxDB.Tests` green live

## Outcome (2027-01-01)

**CR-M109, measured live first, then fixed.** On InfluxDB 2.x, `CountDocuments`:
- counted **20** for 10 points with two fields each, because `count()` counts per field;
- counted **1** for three points stamped an hour ago, in 30 days and in 1900, because `range(start: 0)` ends at now() and
  starts at 1970.

It now pivots the fields into one row per point over the whole storable range (1677-09-22 to 2262-04-11) and counts the
rows through `count(column: "_measurement")`. Flux refuses to count `_time`, and a `map` to a constant lost the rows
(measured). Both tests are green, and red with the old query restored.

**CR-M108.** InfluxDB.Client 5 has a synchronous query API and **no** synchronous write, delete or bucket API, and the
migration interfaces' sync members are synchronous on every backend. So:
- every `*Async` member of `InfluxMigrationStore` now awaits the SDK with the caller's token (they ran the sync members),
  through new `InfluxBucketLookup.FindAsync` / `CreateAsync`;
- the sync members query through `GetQueryApiSync`;
- writes, deletes and bucket calls block only through `InfluxSync.Wait`, the one place, with the reason on it.

`Task1176NoBlockingOutsideInfluxSyncTests` (offline, over the source) fails on a blocking call or a `Task.FromResult`
wrapper anywhere else in the project. It was red with `GetCurrentVersionAsync` put back to its old wrapper.

The async round-trip test (initialise, record, read, current version, remove, a cancelled token) is a **contract pin, not
evidence**: the old wrappers answered the same.

**Judgement call.** A source test keeps the structural promise (no blocking outside `InfluxSync`), as this project already
pins its bookkeeping rules over the store's source. A behavioural test cannot tell an awaited call from a blocked one.

**Found and recorded, not fixed here.** The InfluxDB **store** reads, counts and aggregates over `range(start: 0)` too, so
future and pre-1970 points are invisible to it. That belongs to TASK-910's point-layout decision, and a note is there.

**Also fixed in passing.** `schema-index-and-ddl`'s source list lacked TASK-299's `InlineIndexes.cs`.

Regression: InfluxDB migrations 51 of 51 live, InfluxDB store 95 of 95. Docs: the project's `CLAUDE.md`, and the
`migrations` spec (the count, and the async rule).

**Human test plan:** N/A — headless, covered by live tests.

## Human test plan

N/A — headless, covered by live tests.

Convention gate: full /verify-conventions + verify-birko-conventions run 2027-01-01; 1 finding (the project CLAUDE.md count entry was stale), fixed in this change; 0 nullable warnings in the changed files
