---
id: TASK-1087
parent: EPIC-024
feature: FEATURE-025
# status: todo | in-progress | verify | done | cancelled
status: todo
priority: P2
assignee: agent
created: 2026-12-12
depends-on: [TASK-1086]
blocks: []
related: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# A Birko.CQRS pipeline step that opens the cause per command

## Context

FEATURE-025 D8: operations sent as commands through Birko.CQRS are named after the command automatically, by a
pipeline step that opens the cause scope (TASK-1086) around the handler. D9: it records only command properties the
consumer marked for recording, so nothing (a password, personal data) is recorded by default.

Decisions: D8, D9 in `docs/features/FEATURE-025-event-sourcing-diff-and-cause/decisions.md`.

## Acceptance criteria

- [ ] A command sent through the pipeline with the step registered writes events named after the command.
- [ ] Only properties marked for recording appear in the event's cause parameters; an unmarked property never does.
- [ ] Without the step registered, nothing changes.

## Human test plan

N/A — headless framework behaviour, fully covered by automated tests over the recorded events.
