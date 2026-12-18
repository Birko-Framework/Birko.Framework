---
id: TASK-1103
parent: STORY-060
feature: null
# status: todo | in-progress | verify | done | cancelled
status: todo
priority: P3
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

# edit_file returns up to 8,000 characters of the file on every miss

## Context

Found by TASK-1100's review of Birko.AI's default tools (2026-12-18); filed as its own task by the user's decision (a
feature, not a defect). When `old_text` is not found, `edit_file` answers with a preview of up to 8,000 characters of the file, every time — on a long session the misses alone fill the context. Unblocks: DraCode TASK-312.

## Acceptance criteria

- [ ] A miss answers with the closest matching lines (or a short window around them) instead of the file's head; within the TASK-1100 result cap
- [ ] Tests for a near miss and a file much larger than the preview

## Human test plan

N/A — fully covered by automated tests.
