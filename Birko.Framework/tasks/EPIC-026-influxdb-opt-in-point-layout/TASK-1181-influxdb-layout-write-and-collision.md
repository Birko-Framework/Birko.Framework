---
id: TASK-1181
parent: EPIC-026
status: todo
priority: P2
assignee: ai
created: 2027-01-01
depends-on: [TASK-1180]
blocks: []
findings: []
---

# InfluxDB opt-in layout: writing points, with the collision refusal

## Context

EPIC-026. For an opted-in model, `ModelToPoint` writes the declared tags, the id and the other properties as fields, and
the declared timestamp as the point's time. Single and bulk create, sync and async.

**The collision hazard** (measured in TASK-910): two entities with the same tag values and timestamp are one point, and the
second silently replaces the first. Where can it be detected?
- inside one bulk write: always, cheaply;
- against stored data: a query per write, whose cost is to be measured before deciding.

## Acceptance criteria

- [ ] An opted-in model is written in the new layout; a model without a declaration is written byte for byte as today
      (pinned)
- [ ] A bulk write holding two entities with the same tags and timestamp is refused by name, before anything is written
- [ ] The check against stored data is measured, then decided (built or documented as the caller's promise), and the
      decision recorded
- [ ] Live tests (`BIRKO_INFLUX_HOST`), red with each part reverted

## Human test plan

N/A — headless, covered by live tests.
