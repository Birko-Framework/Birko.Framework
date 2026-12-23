---
id: TASK-1104
parent: STORY-060
feature: FEATURE-026
# status: todo | in-progress | verify | done | cancelled
status: done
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

- [x] A small slack (or the file system's resolution) in the comparison, measured on the coarse case
- [x] A test with a timestamp just before the step's start

## Human test plan

N/A — fully covered by automated tests.

## Outcome (2026-12-19)

The user's decision: 2 s, settable. `FileModificationValidator.Slack` (default `DefaultSlack`, 2 s, FAT's write-time
resolution): a file written no earlier than `StartedAt - Slack` counts as modified; zero compares exactly, a negative
value reads as zero, and the subtraction never goes below `DateTime.MinValue`. Not measured on a real FAT volume: the
test sets the write time FAT would round to (1.5 s before the start) and one past the slack (2.5 s).

Tests: 2 facts in `StepValidatorTests`. New API, so no failing-before split.
