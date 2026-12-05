---
id: TASK-1065
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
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

- [x] After ArrowRight, the check waits (polls, bounded) for card A to appear in `doing` before recording `aMoving`, as
      TASK-1058's `combo()` / `key()` wait for the change instead of a fixed pause.
- [x] The kanban block passes in 30 of 30 runs under the same soak (framework build loop alongside) and at
      `PG_CPU_THROTTLE=4`.

## Out of scope

- b-kanban itself: the Escape put the card back every time.

## Human test plan

N/A — a check-timing fix, covered by the soak and keyboard-check in CI.

## Done (2026-12-05, Playground 1679fd6)

- Reading A's column now polls (up to 2 s) for `doing`, and Escape's way back for `todo` instead of a fixed 60 ms.
- **A second cause, found at 4x throttle:** with the polling in, A once never moved at all. The drop of card D puts
  focus back on D a frame later; under throttling that landed after the check focused A, so Space picked up D. The check
  now waits for that refocus, then for focus on A, and names the precondition if it does not hold.
- Measured: 30 of 30 under the framework-build soak; at 4x throttle, 1 failure in 6 before the refocus wait, then 8 of 8
  that reached the block (+11 traced runs), 0 failures.
