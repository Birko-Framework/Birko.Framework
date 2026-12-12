---
id: TASK-1081
parent: EPIC-024
feature: FEATURE-025
# status: todo | in-progress | verify | done | cancelled
status: todo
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

- [ ] A top-level scalar change yields one entry with old and new value; no change yields an empty diff.
- [ ] A nested object change yields an entry per changed nested field, by path.
- [ ] List items with a Guid (or a marked key) are matched by identity: an inserted item reads as one addition, not as every later item changed; a removed item as one removal; a changed item field by field.
- [ ] Plain-value lists yield values added and removed; a list marked order-sensitive is recorded whole; a list of objects with no identity is recorded whole.
- [ ] Bookkeeping fields never appear in a diff.
- [ ] apply(before, compute(before, after)) equals after, for every shape above (a property test over generated pairs).
- [ ] The diff round-trips through the framework serializer.

## Human test plan

N/A — headless framework behaviour, fully covered by automated tests over the recorded events.
