---
id: TASK-1183
parent: EPIC-026
status: todo
priority: P2
assignee: ai
created: 2027-01-01
depends-on: [TASK-1182]
blocks: []
findings: []
---

# InfluxDB opt-in layout: update and delete by id

## Context

EPIC-026. A Flux delete predicate accepts only tags and time, and in the new layout the id is a field. So a delete first
finds the entity's point (by the id field), then deletes it by its tags and timestamp. An update that keeps tags and
timestamp overwrites the same point. An update that changes either must delete the old point as well, or the entity
appears twice.

## Acceptance criteria

- [ ] Delete by id and by filter remove exactly the entity's point; an update that changes a tag or the timestamp leaves
      one point, not two
- [ ] The update-miss contract holds: an id that is not stored is reported, as on every backend
- [ ] Live tests, red with the old-point delete removed

## Human test plan

N/A — headless, covered by live tests.
