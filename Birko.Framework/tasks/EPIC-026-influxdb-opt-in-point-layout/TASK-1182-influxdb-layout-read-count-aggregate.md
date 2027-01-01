---
id: TASK-1182
parent: EPIC-026
status: done
priority: P2
assignee: ai
created: 2027-01-01
depends-on: [TASK-1181]
blocks: []
findings: []
---

# InfluxDB opt-in layout: reading, counting and aggregating

## Context

EPIC-026. An opted-in model's points carry the entity's own timestamp, so they may be in the future or before 1970. Today's
`range(start: 0)` misses both (measured in TASK-1176), so reads for the new layout use the whole storable range.
Reads pivot by time and tags and filter on the id **field**. Count and the aggregate plan follow the same shape.

## Acceptance criteria

- [x] Read all, read by filter, read by id, count and aggregate return the right rows for an opted-in model, including
      points in the future and before 1970
- [x] Today's layout reads exactly as before (pinned)
- [x] Live tests, red with the old range or the old id filter restored

## Outcome (2027-01-01)

**Reading the opt-in layout.** `InfluxReadPlan` now produces every read query: the bulk read, the read by id, the single
read and the count. `InfluxRecords.ToModel` is the one record mapper, and both stores' `MapRecordToModel` delegate to it,
keeping the CR-L122 structural refusal.
- **The original layout's four queries are unchanged.** They are pinned as literal strings from `9d0ac2de`.
- **An opted-in model is read over the whole range InfluxDB stores** (`WholeRange`, nanosecond limits), so points in the
  future (2100) and before 1970 (1950, 1960) are found. `range(start: 0)` misses both, as TASK-1176 measured.
- **Its read by id filters the `Guid` field after the pivot**, then takes the newest point.
- **Its single read uses the bulk pipeline**, which is one table.
- **Its timestamp comes from the point's time**, as UTC; a `DateTimeOffset` comes back at offset zero and equals the
  written instant.
- **Aggregation already runs in memory over `Read`** on both stores (TASK-906), so it follows.
- **Reading and counting are no longer refused.** Updating and deleting still are, until TASK-1183. TASK-1181's read
  refusals are inverted (rule 56).

**Found and fixed: enums read back as their default, in both layouts.** An enum is written as its name, but the mapper's
`Convert.ChangeType` threw on the name and the per-property skip swallowed it. No test read an enum back. Enums are now
read by name; the live test `Live_an_enum_reads_back_in_the_original_layout` was red without the fix.

**Found and filed, not fixed: TASK-1187 (P1).** In the original layout, a read by id, `ReadFirst` and the single
`Read(filter)` all throw against a real server: `last: no column "_value" exists`, from `last()` after a pivot. Measured
live; only the bulk read works. The TASK-720 tests used a fake query API. The task pins the original queries, so the fix
is its own commit, next.

**Proof.** `Task1182InfluxReadLayoutTests`: 6 tests, 4 of them live. Each break below was applied alone and restored from
a snapshot with `cmp`:

| Break | Tests failed |
|---|---|
| the whole range replaced by `range(start: 0)` | 3 of 6 |
| the read by id's whole range replaced | 4 |
| the id filtered as a tag, before the pivot | 4 |
| the enum branch removed | 3 |
| the timestamp mapping removed | 3 |

A `?:` typing bug (a `DateTime` timestamp boxed as `DateTimeOffset`) was caught by the first live run.

**Regression:** `Birko.Data.InfluxDB.Tests` 124 of 124 live; `Birko.Data.InfluxDB.ViewModel.Tests` 5 of 5.

## Human test plan

N/A — headless, covered by live tests.

Convention gate: clean (generic + verify-birko-conventions)
