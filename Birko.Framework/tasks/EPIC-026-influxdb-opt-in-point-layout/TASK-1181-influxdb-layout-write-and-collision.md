---
id: TASK-1181
parent: EPIC-026
status: done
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

- [x] An opted-in model is written in the new layout; a model without a declaration is written byte for byte as today
      (pinned)
- [x] A bulk write holding two entities with the same tags and timestamp is refused by name, before anything is written
- [x] The check against stored data is measured, then decided (built or documented as the caller's promise), and the
      decision recorded
- [x] Live tests (`BIRKO_INFLUX_HOST`), red with each part reverted

## Outcome (2027-01-01)

**Writing the opt-in layout.** `InfluxPoints.ToPoint` is now the one point producer; both stores' `ModelToPoint` delegate
to it and stay virtual.
- A model with no declaration is written byte for byte as before. The line protocol was captured at `9d0ac2de` and
  pinned.
- An opted-in model is written with its `[InfluxTag]` properties as tags, leaving a null or empty tag off.
- The id and every other property are written as fields.
- The declared property is the point's time:
  - a UTC `DateTime` is written as is;
  - a local `DateTime` is converted to UTC;
  - a `DateTimeOffset` is written as the instant it names;
  - a `DateTime` of unspecified kind is refused by name, because its instant is unknown (no quiet fallback).
- The point is now built before the write's `try`, so that refusal is not rewrapped as a failed write (rule 9).

**The collision refusal.** A bulk create holding two items with the same tags and timestamp is refused with
`ArgumentException`, naming both items, the tags and the time. Nothing in that batch is written.

**Against stored data: measured, then decided as the caller's promise.**
- 200 writes over a bucket of 10,000 / 100,000 points:

  | Stored points | Write alone | Existence query plus write |
  |---|---|---|
  | 10,000 | 4.70 ms | 10.62 ms |
  | 100,000 | 4.48 ms | 11.98 ms |

- InfluxDB has no conditional write, so a check-then-write would still race.
- The decision is recorded in the spec and the project `CLAUDE.md`. The measurement stays in
  `Measure_a_write_against_a_checked_write`, gated on `BIRKO_INFLUX_MEASURE`.

**Rule 55, for what is not built yet.** Init no longer refuses a declared model, but still refuses an invalid declaration
by name. Reading (by id, by filter, all), counting, updating and deleting, single and bulk, on both stores, throw
`NotSupportedException` naming EPIC-026 (`InfluxPoints.RequireBuilt`). TASK-1182 and TASK-1183 lift these. TASK-1180's
init-refusal test is inverted (rule 56), not deleted.

**Proof.** `Task1181InfluxWriteLayoutTests`: 14 tests, 5 of them live. Each break below was applied alone and its file
restored from a snapshot with `cmp`:

| Break | Tests failed |
|---|---|
| the duplicate check disabled | 2 of 23 |
| the sync bulk call removed | 1 |
| the async bulk call removed | 1 |
| `RequireBuilt` always passing | 2 |
| the new layout forced to the original | 6 |
| unspecified kind accepted | 2 |
| the point built inside the `try` | 1 |

An earlier break loop restored files with `git checkout`, which undid the uncommitted store wiring and failed silently on
the untracked helper. I caught it, re-applied the wiring, and re-ran every break from a green baseline.

**Regression:** `Birko.Data.InfluxDB.Tests` 118 of 118 live; `Birko.Data.InfluxDB.ViewModel.Tests` 5 of 5.

Spec: `backend-store-implementations` now has the layout requirement. TASK-1180 had not respecced it, so this covers
both tasks.

## Human test plan

N/A — headless, covered by live tests.

Convention gate: clean; 2 CS8629 in the touched stores pre-exist (recorded at TASK-1180, TASK-456 sweep) (generic + verify-birko-conventions)
