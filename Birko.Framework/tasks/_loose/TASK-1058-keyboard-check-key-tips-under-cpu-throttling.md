---
id: TASK-1058
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: todo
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

- [ ] Find which step the key tips lose under 4× (the mode, the tab tips, or the letter) and why.
- [ ] If the check: each step waits for the state it needs (the tips shown, the mode active) instead of a fixed pause; if
      the component: fixed, red first.
- [ ] keyboard-check passes at `PG_CPU_THROTTLE=4` in 3 of 3 runs.

## Human test plan

N/A — covered by automated checks.
