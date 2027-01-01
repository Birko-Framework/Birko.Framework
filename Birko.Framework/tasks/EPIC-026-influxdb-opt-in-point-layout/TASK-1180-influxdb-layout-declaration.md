---
id: TASK-1180
parent: EPIC-026
status: done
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

- [x] The declaration and the resolved plan exist; a model with no declaration resolves to today's layout
- [x] Refused by name at resolution: two timestamp properties; a timestamp that is not a date type; a tag of an
      unsupported type; a tag on the id
- [x] Tests for each case, red with the check removed

## Outcome (2027-01-01)

**The declaration.**
- `[InfluxTimestamp]` on exactly one non-nullable `DateTime` / `DateTimeOffset` property opts a model into the new
  layout and names the point's time.
- `[InfluxTag]` marks its tags: string, enum, bool or Guid.
- Every other property is a field; the id too, in the new layout.
- No class-level switch: marking the timestamp is the opt-in.

**The plan.** `InfluxPointLayout.For(type)` resolves a type once and caches it. It is the one producer the write, read,
update and delete tasks (TASK-1181 to TASK-1183) consume. A model with no declaration resolves to the original layout
(`PerEntitySeries`).

**Refused by name at resolution:**
- two timestamps;
- a nullable or non-date timestamp;
- tags without a timestamp (they would be ignored);
- a tag of an unsupported type;
- a tag on the id.

**Rule 55, until the layout is built.** Both stores refuse an opted-in model at init (`NotSupportedException`, naming
EPIC-026). A declaration is therefore never accepted and then written or read in the old layout. TASK-1181 to TASK-1183
lift the refusal as they build the layout.

**Proof.** `Task1180InfluxPointLayoutTests`, 10 tests. Each of the five resolution checks, and the store guard, was
removed in turn; each revert failed its test.

Regression: `Birko.Data.InfluxDB.Tests` 105 of 105.

Gate: two pre-existing CS8629 warnings (`Guid.Value` after a store delegate) sit in the touched store files and are left
for the TASK-456 sweep.

**Human test plan:** N/A — headless, covered by tests.

## Human test plan

N/A — headless, covered by tests.

Convention gate: full /verify-conventions + verify-birko-conventions run 2027-01-01; 2 findings (the project CLAUDE.md components, the Recent Updates entry), both fixed here; 2 pre-existing CS8629 in the touched store files left for the TASK-456 sweep
