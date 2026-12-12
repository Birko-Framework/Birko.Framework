---
id: TASK-1085
parent: EPIC-024
feature: FEATURE-025
# status: todo | in-progress | verify | done | cancelled
status: todo
priority: P2
assignee: agent
created: 2026-12-12
depends-on: [TASK-1084]
blocks: []
related: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# Rebuilding an entity from diff events, with a snapshot every N updates

## Context

FEATURE-025 D2: an entity is rebuilt by applying its diffs in order on top of the latest full state (its create
event or the latest snapshot); in diff mode the wrapper writes a full snapshot event every N updates (default 100,
configurable per store), so rebuilding a long-lived entity reads at most N diffs. The wrappers' rebuild path
(`EventSourcedAggregate.LoadFromEvents` / the read path) does not interpret `EventData` today.

Decisions: D2 in `docs/features/FEATURE-025-event-sourcing-diff-and-cause/decisions.md`.

## Acceptance criteria

- [ ] Rebuilding an entity in diff mode yields the state the store holds, after creates, updates and a mixed stream (full events written before switching to diff).
- [ ] A snapshot event is written every N diff updates; rebuilding starts from the latest snapshot.
- [ ] Rebuilding to a given version stops there (needed by D13's restore later).
- [ ] A stream of full events rebuilds as today.

## Human test plan

N/A — headless framework behaviour, fully covered by automated tests over the recorded events.
