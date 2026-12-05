---
id: TASK-1066
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P3
assignee: agent
created: 2026-12-05
depends-on: []
blocks: []
related: [TASK-1058, TASK-1060]
findings: []
pr: null
github-issue: null
jira-key: null
---

# keyboard-check's carousel stop-button check reads the opacity after a fixed 250 ms, mid-fade

## Context

Found by TASK-1060's soak (2026-12-05): 30 runs of the Playground's `keyboard-check.mjs` while the framework solution
rebuilt in a loop (`dotnet build --no-incremental`, 32 builds alongside). 1 of 30 runs failed with:

```
FAIL …and shows it (opacity 0.94389, "Start automatic slide show")
```

The carousel hover-mode block (`keyboard-check.mjs` ~line 1700) Tabs onto the stop button, waits a fixed `settle()` of
250 ms, and expects its opacity to be exactly `1`. Under load the fade-in was still running (0.94). Focus had landed on
the button (the previous check passed), so the component behaved; the check sampled mid-transition. Same class as
[[TASK-1058]] (fixed pauses).

## Acceptance criteria

- [x] The check waits (polls, bounded, e.g. up to 2 s) for the opacity to reach `1` (and, for the hidden-at-rest check,
      `0`) instead of a fixed 250 ms.
- [x] The carousel block passes in 30 of 30 runs under the same soak and at `PG_CPU_THROTTLE=4`.

## Out of scope

- b-carousel's transition duration.

## Human test plan

N/A — a check-timing fix, covered by the soak and keyboard-check in CI.

## Done (2026-12-05, Playground 1679fd6)

All seven opacity checks of the block (not only the one that failed) wait up to 2 s for the expected value via
`settleTo`. Measured: 30 of 30 under the framework-build soak, and every throttled run that reached the block (8 + 11
traced), 0 failures.
