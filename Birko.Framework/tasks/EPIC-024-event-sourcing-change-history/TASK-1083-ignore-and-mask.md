---
id: TASK-1083
parent: EPIC-024
feature: FEATURE-025
# status: todo | in-progress | verify | done | cancelled
status: todo
priority: P2
assignee: agent
created: 2026-12-12
depends-on: [TASK-1081]
blocks: [TASK-1084]
related: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# Ignore and mask entity fields in events, per entity and per store

## Context

FEATURE-025 D9 (the owner asked for it per entity, set where the store is wrapped): a field can be left out of every
event, or recorded only as "changed" without its values (a password hash). An attribute on the model, and the same lists
given when wrapping a store whose model cannot be annotated. Applies to full, diff and snapshot payloads alike.

Decisions: D9 in `docs/features/FEATURE-025-event-sourcing-diff-and-cause/decisions.md`.

## Acceptance criteria

- [ ] An ignored field never appears in a full, diff or snapshot event.
- [ ] A masked field appears in a diff as changed with no old or new value, and in a full or snapshot event without its value.
- [ ] The same lists given at wrapping time behave as the attributes.
- [ ] Rebuilding (TASK-1085) leaves an ignored or masked field at its default; documented as the limit, also for undo (D13).

## Human test plan

N/A — headless framework behaviour, fully covered by automated tests over the recorded events.
