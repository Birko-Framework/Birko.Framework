---
id: TASK-1089
parent: EPIC-024
feature: FEATURE-025
# status: todo | in-progress | verify | done | cancelled
status: todo
priority: P2
assignee: agent
created: 2026-12-12
depends-on: [TASK-1084, TASK-1085, TASK-1086, TASK-1087]
blocks: []
related: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# Documentation: the modes, the cause, and mapping diffs to typed notices

## Context

FEATURE-025 D5: the framework records generic diffs; turning them into a consumer's typed notices (FinStat's 98,
"name changed") is the consumer's rule over the diff. Document the modes, the cause, the filtering and the limits, with
an example of such a rule.

Decisions: D5 in `docs/features/FEATURE-025-event-sourcing-diff-and-cause/decisions.md`.

## Acceptance criteria

- [ ] Birko.Data.EventSourcing README and CLAUDE.md describe full and diff mode, the payload kinds, snapshots, the cause scope and the CQRS step, ignore and mask, and the limits (masked fields cannot be restored).
- [ ] An example maps a diff to a typed notice ("the diff contains Name" → "name changed").
- [ ] A CLAUDE.md Recent Updates entry; FinStat told.

## Human test plan

N/A — headless framework behaviour, fully covered by automated tests over the recorded events.
