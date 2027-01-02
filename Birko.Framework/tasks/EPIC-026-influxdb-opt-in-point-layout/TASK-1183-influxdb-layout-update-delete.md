---
id: TASK-1183
parent: EPIC-026
status: done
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

- [x] Delete by id and by filter remove exactly the entity's point; an update that changes a tag or the timestamp leaves
      one point, not two
- [x] The update-miss contract holds: an id that is not stored is reported, as on every backend
- [x] Live tests, red with the old-point delete removed

## Outcome (2027-01-02)

**Updating and deleting the opt-in layout.** The id is a field, and a Flux delete predicate names only tags and time, so
both operations find the stored point by the id field first. Its key is the time plus the tags present on it.
- **An update that keeps the key** overwrites the point.
- **An update that changes the time or a tag** writes the new point, then deletes the old one by its key, so the entity has
  one point; a failure in between leaves it twice, never lost. In the one case where the old key's delete would also match
  the new point (same time, every old tag kept, a tag added), the old point is deleted first.
- **A delete** removes the point by its key.

**The update-miss contract, as on every backend.**
- An update of an id that is not stored throws `EntityNotFoundException` and writes nothing.
- A bulk update refuses two items that would be one point, updates the stored entities, then names the missing ones.
- `SaveAsync` catches the miss and creates the entity (the sync `Save` inherits the base upsert).
- A delete of a key that is not stored is a no-op.

This needs a read before the write, which the contract's remark ruled out. It is recorded as the one exception in
`EntityNotFoundException`'s remarks and the stores' TASK-555 remarks: InfluxDB reports no matched count, and the point's
key is needed anyway. Today's layout still never reports a miss.

**Judgement call: refuse rather than over-delete.** A delete predicate cannot say a tag is absent. A point that leaves a
declared tag empty would therefore be deleted together with any other entity's point that shares its time and present
tags. In that case, and only when a tag is empty, the store lists the ids under the key and refuses
(`InvalidOperationException` naming both, nothing changed). The stricter alternative, refusing every declared model with a
nullable tag, was rejected: it would refuse models that never actually collide.

**Rule 53.** `RequireBuilt` is gone, since every operation is now built. TASK-1181's refusal test is inverted (rule 56).

**Proof.** `Task1183InfluxUpdateDeleteLayoutTests`: 10 live tests. Each break below was applied alone and restored from a
snapshot with `cmp`:

| Break | Tests failed (of 10) |
|---|---|
| the old-point delete removed | 2 |
| delete-first order reversed in the covering case | 1 |
| `RequireOnly` disabled | 1 |
| `IsExact` always true | 1 |
| the miss not reported | 2 |
| the `SaveAsync` catch removed | 1 |
| the bulk duplicate check removed | 1 |
| the declared delete branch removed | 2 |

**Regression:** `Birko.Data.InfluxDB.Tests` 137 of 137 live; ViewModel 5 of 5.

**Human test plan:** N/A — headless, covered by live tests.

## Human test plan

N/A — headless, covered by live tests.

Convention gate: 1 finding (the update-miss contract's no-pre-read remark), resolved by recording the InfluxDB opt-in layout as its documented exception; 2 new CS8629 fixed, 2 pre-existing remain (TASK-456) (generic + verify-birko-conventions)
