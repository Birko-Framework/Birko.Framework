---
id: TASK-1065
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: todo
priority: P3
assignee: agent
created: 2026-12-05
depends-on: []
blocks: []
related: [TASK-955, TASK-1058, TASK-1060]
findings: []
pr: null
github-issue: null
jira-key: null
---

# keyboard-check's kanban Escape check reads the card's column before the keyboard move has rendered

## Context

Found by TASK-1060's soak (2026-12-05): 30 runs of the Playground's `keyboard-check.mjs` while the framework solution
rebuilt in a loop (`dotnet build --no-incremental`, 32 builds alongside). 3 of 30 runs failed with:

```
FAIL TASK-955: Escape puts a travelling card back (shown in todo while moving, then todo; data todo)
```

The check (`keyboard-check.mjs`, the TASK-955 block, ~line 1826) focuses card A, presses Space and ArrowRight, and reads
A's column **at once**, with no wait. In the failing runs the move had not rendered yet (`aMoving` = `todo`, expected
`doing`). Escape then put the card back correctly (`todo` / `todo`). So the component behaved; the check read too early.
It never failed in CI or in the 155 earlier runs (TASK-1060), only under non-browser CPU load. Same class as
[[TASK-1058]] (fixed pauses between keys).

## Acceptance criteria

- [ ] After ArrowRight, the check waits (polls, bounded) for card A to appear in `doing` before recording `aMoving`, as
      TASK-1058's `combo()` / `key()` wait for the change instead of a fixed pause.
- [ ] The kanban block passes in 30 of 30 runs under the same soak (framework build loop alongside) and at
      `PG_CPU_THROTTLE=4`.

## Out of scope

- b-kanban itself: the Escape put the card back every time.

## Human test plan

N/A — a check-timing fix, covered by the soak and keyboard-check in CI.
