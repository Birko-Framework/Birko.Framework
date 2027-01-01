---
id: TASK-1176
parent: STORY-042
status: todo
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

- [ ] Measured first, live (InfluxDB 2.x, `BIRKO_INFLUX_HOST`): the count of a two-field measurement, before any change
- [ ] The count returns points (one `_field`, or a pivot), in the migrator and the stores if they share it; the live test
      is red with the old pipeline
- [ ] The migrations surface awaits the SDK; no `GetAwaiter().GetResult()` or `Task.FromResult` wrapper left, and the
      sync surface does the blocking at one place, if it must exist
- [ ] `Birko.Data.Migrations.InfluxDB.Tests` green live

## Human test plan

N/A — headless, covered by live tests.
