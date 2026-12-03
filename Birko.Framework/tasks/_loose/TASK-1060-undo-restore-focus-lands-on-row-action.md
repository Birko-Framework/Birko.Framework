---
id: TASK-1060
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: todo
priority: P2
assignee: agent
created: 2026-12-03
depends-on: []
blocks: []
related: [TASK-989, TASK-1056, TASK-1058]
findings: []
pr: null
github-issue: null
jira-key: null
---

# After a keyboard Undo on a rows page, focus sometimes lands on the restored row's Edit button, not the row

## Context

Found while measuring [[TASK-1058]] (2026-12-03). keyboard-check's TASK-989 rows-page block: Tab and Down reach row Bravo,
a keyboard delete moves focus to the toast's Undo, Enter restores the row, and focus should go to the restored row
(`tr[data-id=b]`). Intermittently, at normal speed, it is on `button[data-id=edit]` (the row's Edit action) instead, and
the next step's arrow keys move from there (`button[data-id=delete]`). Other runs fail earlier in the same flow ("a second
keyboard delete moved focus to Undo", "Tab moves from Undo to the toast's ×"), and the toast left behind then breaks
later key-tip steps.

Measured on a busy machine: the committed keyboard-check (`fa18661`) failed in 3 of 3 runs, TASK-1058's version in 3 of
8; on a quiet machine earlier the same day, 5 of 5 passed. GitHub's runner passed it twice. So timing-dependent; whether
the test or `base-crud-page`'s restore path (`_focusRestored`: focus the row, else a frame later, else the table) is at
fault is not known yet.

## Acceptance criteria

- [ ] Reproduced on demand (CPU throttling, or the block run alone in a loop) and the cause named: the check's timing,
      or the component's focus after a restore (red first if so).
- [ ] Fixed; the rows-page block passes in 10 of 10 runs at normal speed and at `PG_CPU_THROTTLE=4`.

## Human test plan

In a Shell CRUD page with row actions (the Playground's rows page or Symbio): with the keyboard only, Tab to a row,
delete it from its actions, press Enter on the toast's Undo. Focus must be on the restored row (its outline), and Down
moves to the next row, every time.
