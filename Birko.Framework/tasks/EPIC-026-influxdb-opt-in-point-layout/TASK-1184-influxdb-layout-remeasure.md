---
id: TASK-1184
parent: EPIC-026
status: todo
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

- [ ] The table recorded in this task, alongside TASK-910's
- [ ] A decision on native Flux aggregation for opted-in models, from the numbers

## Human test plan

N/A — a measurement.
