---
id: TASK-1104
parent: STORY-060
feature: null
# status: todo | in-progress | verify | done | cancelled
status: todo
priority: P4
assignee: ai
created: 2026-12-18
depends-on: []
blocks: []
related: [TASK-1100]
spawned-from: TASK-1100
pr: null
github-issue: null
jira-key: null
---

# FileModificationValidator compares write times with no slack

## Context

Found by TASK-1100's review of Birko.AI's default tools (2026-12-18); filed as its own task by the user's decision (a
feature, not a defect). `FileModificationValidator` compares a file's last-write time with a step's start exactly; file systems keep coarse timestamps (FAT 2 s, some network shares), so a file written in the same instant can read as older (seen with DraCode TASK-283; harmless in practice so far). Unblocks: DraCode TASK-283's follow-up.

## Acceptance criteria

- [ ] A small slack (or the file system's resolution) in the comparison, measured on the coarse case
- [ ] A test with a timestamp just before the step's start

## Human test plan

N/A — fully covered by automated tests.
