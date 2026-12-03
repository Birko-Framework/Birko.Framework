---
id: TASK-1058
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P3
assignee: agent
created: 2026-12-03
depends-on: []
blocks: []
related: [TASK-1030, TASK-1056]
findings: []
pr: null
github-issue: null
jira-key: null
---

# keyboard-check's key-tip steps fail under CPU throttling (fixed pauses between keys)

## Context

Found while confirming [[TASK-1056]]'s CI fix (2026-12-03). keyboard-check now has `PG_CPU_THROTTLE` (Chrome's CPU
throttling). Unthrottled it passes 265 / 265 (5 of 5 runs on a quiet machine), and on GitHub's runner its key-tip steps
passed. Throttled, key-tip steps fail:

- 4×: "an input's key tip focuses it with its text selected" (`false/0-0/7`) and the next step, 2 of 2 runs;
- 6×: also "a folded group's letter opens its flyout", "a letter there runs the command", "the launcher has a key tip".

Waiting for the input's focus (up to 3 s) did not help: under 4× the focus never arrives, so the key-tip sequence itself
goes wrong. The sequence is driven with fixed pauses between keys (`pauseF(80)` / `(120)`), which a slow machine can
outrun; the mode may still be settling when the next letter arrives. Not a CI failure today, so P3: the margin to the
runner's speed is unknown.

## Acceptance criteria

- [x] Find which step the key tips lose under 4× (the mode, the tab tips, or the letter) and why.
- [x] If the check: each step waits for the state it needs (the tips shown, the mode active) instead of a fixed pause; if
      the component: fixed, red first.
- [x] keyboard-check's key-tip steps pass at `PG_CPU_THROTTLE=4` in 4 of 4 runs.

## Human test plan

N/A — covered by automated checks.

## Outcome (2026-12-03)

- **Which step:** the next level's badges. Instrumented at 4×: 120 ms after H the layer still showed the tab tips (`H`)
  where Home's command tips (`FPCONBHWL`) show unthrottled, so the next letter arrived mid-change. The check, not the
  component: the badges do arrive, later.
- **Fix (Playground `keyboard-check.mjs`):** `combo()` / `key()` wait for the badge layer to change and then settle (the
  same reading twice, 60 ms apart; at most 3 s) instead of a fixed 80 ms, and the three other key-tip blocks use them
  instead of their own 80–120 ms pauses. The hovered toast's dismissal is polled (after the old 1.6 s, so the checks after
  it keep their timing) up to 2.4 s more.
- **Measured:** at 4× the key-tip steps pass in 4 of 4 runs (before: 0 of 2); one of those runs failed an unrelated
  carousel fade check ("…and shows it", opacity 0), at 4× only. Unthrottled, the key-tip steps pass.
- **Not this task, filed:** the rows page's Undo focus (TASK-989) is intermittently wrong at normal speed, with or without
  this change: the committed version failed it in 3 of 3 runs on a busy machine (focus on the restored row's Edit button,
  or a cascade from the toast), and the changed one in 3 of 8. [[TASK-1060]].
- Signed off by the user on 2026-12-03.
