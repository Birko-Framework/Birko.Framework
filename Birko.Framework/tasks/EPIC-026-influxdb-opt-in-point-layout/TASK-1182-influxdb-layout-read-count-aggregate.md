---
id: TASK-1182
parent: EPIC-026
status: todo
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

- [ ] Read all, read by filter, read by id, count and aggregate return the right rows for an opted-in model, including
      points in the future and before 1970
- [ ] Today's layout reads exactly as before (pinned)
- [ ] Live tests, red with the old range or the old id filter restored

## Human test plan

N/A — headless, covered by live tests.
