---
id: TASK-1081
parent: EPIC-024
feature: FEATURE-025
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-12
depends-on: []
blocks: [TASK-1083, TASK-1084]
related: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# The diff engine: a deep diff between two entity states, and applying one

## Context

FEATURE-025 D6 (the owner, 2026-12-12): a change lists each changed field with its old and new value. Nested
objects are followed field by field (a path per field). Lists of items with an identity (the model's `Guid`, or a
property marked as the key) are matched by it: an item added, removed, or changed field by field. Lists of plain values
are compared as values added and removed, or recorded whole when their order matters. Lists of objects with no identity
are recorded whole. D4: the bookkeeping fields (`Version`, `CreatedAt`, `UpdatedAt`, `PrevUpdatedAt`) never count as a
change.

A pure component, no store: compute(before, after) → diff (empty when nothing real changed), and apply(state, diff) →
state, so the wrappers (TASK-1084) and rebuilding (TASK-1085) share one producer. The diff is serializable and carries
the old values, which undo (D13, later) inverts.

Decisions: D6, D4 in `docs/features/FEATURE-025-event-sourcing-diff-and-cause/decisions.md`.

## Acceptance criteria

- [x] A top-level scalar change yields one entry with old and new value; no change yields an empty diff.
- [x] A nested object change yields an entry per changed nested field, by path.
- [x] List items with a Guid (or a marked key) are matched by identity: an inserted item reads as one addition, not as every later item changed; a removed item as one removal; a changed item field by field.
- [x] Plain-value lists yield values added and removed; a list marked order-sensitive is recorded whole; a list of objects with no identity is recorded whole.
- [x] Bookkeeping fields never appear in a diff.
- [x] apply(before, compute(before, after)) equals after, for every shape above (a property test over generated pairs).
- [x] The diff round-trips through the framework serializer.

## Outcome (2026-12-29)

**What was built.** `Birko.Data.EventSourcing/Diffs/`:
- `EntityDiffer.Compute(before, after)` produces an `EntityDiff` (a list of `FieldChange`: path, kind, old and new
  value, and for list items a key or index). `EntityDiffer.Apply(state, diff)` applies one to a copy.
- One producer for TASK-1084 (diff mode in the wrappers) and TASK-1085 (rebuilding). Not wired into the wrappers yet.

**Behaviour (D6, D4)**
- A scalar change is one `Set` with old and new value; no real change is an empty diff.
- A nested object is diffed field by field by path. One that appears or disappears is set whole.
- List items with an identity (`[DiffKey]`, else a `Guid`) are matched by it:
  - an insert is one `ItemAdded` with its index, not every later item changed;
  - a removal is one `ItemRemoved`;
  - a change is field by field under `[key]`;
  - a change of order among kept items is `ItemsReordered`, so `Apply` restores the exact order.
- A plain-value list is a set (`ValueAdded` / `ValueRemoved`; a reorder alone is no change). These are recorded whole:
  `[DiffOrdered]` lists, lists of objects without a complete distinct identity, lists of lists, and dictionaries.
- `Version`, `CreatedAt`, `UpdatedAt`, `PrevUpdatedAt` never count, at any depth.
- Values coming back from a serializer round trip (`JsonElement`) are converted to the member's type through the same
  serializer.

**Judgement calls (within D6), recorded**
- *Reorders of keyed items are a change of their own.* Otherwise `Apply` cannot reproduce `after`, and the property test
  would only hold up to order.
- *Unmarked plain lists are sets.* That is D6's reading ("added and removed, or whole when order matters"). So
  `Apply(before, diff)` equals `after` up to that list's order.
- *Bookkeeping skipped at every depth,* since a nested model carries the same fields.
- *Path as a list of segments,* with `[key]` marking a key (no property name can start with `[`), so a key needs no
  escaping.
- *A depth guard of 64* (refused by name), against cycles.

**Tests.** `Task1081EntityDifferTests`, 8 cases, one per acceptance row:
- the property test: 500 generated pairs, each diff serialized, read back and applied, equal to `after`;
- a serializer round trip;
- `Apply` leaving the source untouched.

Split: two deliberate breaks of `Apply`:
- adding items at the end instead of their index failed the property test;
- skipping the reorder failed the reorder test and the property test.

EventSourcing 62/62; all 7 importing test projects build.

Respec: `store-decorator-composition` gains the requirement and two scenarios. Docs: Birko.Data.EventSourcing
`CLAUDE.md`. Recent Updates entry.

## Human test plan

N/A — headless framework behaviour, fully covered by automated tests over the recorded events.
