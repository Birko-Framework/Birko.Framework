---
id: TASK-1180
parent: EPIC-026
status: todo
priority: P2
assignee: ai
created: 2027-01-01
depends-on: []
blocks: []
findings: []
---

# InfluxDB opt-in layout: the declaration

## Context

EPIC-026, from [[TASK-910]]'s decision. A model opts into the new layout by declaring it; a model that declares nothing keeps
today's layout unchanged.

Proposed shape, to be confirmed in this task's plan:
- `[InfluxTimestamp]` on exactly one `DateTime` / `DateTimeOffset` property opts the model in and names the point's time;
- `[InfluxTag]` on each property that becomes a tag (string, enum, bool or Guid; low cardinality is the caller's
  promise);
- every other property is a field, and in the new layout the id is a field too.

The declaration is resolved **once per type** into a layout plan that every read and write path consumes (one producer),
the way `DataBase.LoadIndexes` resolves a table.

## Acceptance criteria

- [ ] The declaration and the resolved plan exist; a model with no declaration resolves to today's layout
- [ ] Refused by name at resolution: two timestamp properties; a timestamp that is not a date type; a tag of an
      unsupported type; a tag on the id
- [ ] Tests for each case, red with the check removed

## Human test plan

N/A — headless, covered by tests.
