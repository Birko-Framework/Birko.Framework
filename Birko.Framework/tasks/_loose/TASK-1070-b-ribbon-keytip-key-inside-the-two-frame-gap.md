---
id: TASK-1070
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: todo
priority: P3
assignee: agent
created: 2026-12-06
depends-on: []
blocks: []
related: [TASK-1068, TASK-813]
findings: []
pr: null
github-issue: null
jira-key: null
---

# b-ribbon: a key pressed in the two frames after a tab's key tip acts on the old level, and the mode comes back after it ended

## Context

Found by TASK-1068 (2026-12-06). In key-tip mode, a tab's letter (`_actOnKeytip`, `b-ribbon.ts` ~line 2479) selects the
tab and shows the command tips two `requestAnimationFrame`s later. Measured: the badge layer reads `open:AH`, then
`open:` (selecting the tab re-renders the ribbon, which morphs the badges away while the layer stays open) for two
frames, then `open:S`.

Until those frames run, `_keytipLevel` is still `'tabs'` and `_keytipTargets` the tab badges, so:

- **Escape** in the gap ends the mode (`'tabs'` level), and the pending frame then calls `_showKeytips('commands')`: the
  command tips appear after the person left the mode, and the next letter they type runs a command instead of being
  typed. Seen in TASK-1068's failing runs ("Escape goes back to the tab tips (S)").
- **A letter** in the gap is matched against the tab badges, not the commands.

The flyout, gallery and menu branches (`requestAnimationFrame(() => …this._showKeytips(...))`) have the same shape, one
frame each.

A person needs to press within ~33 ms on a normal machine, longer on a slow or busy one.

## Acceptance criteria

- [ ] A level change pending in a frame is cancelled when the mode ends or moves to another level before it runs (a
      generation counter, or cancelAnimationFrame), so Escape in the gap leaves the mode off.
- [ ] A key in the gap does not act on the old level: either it waits for the new level, or the level is set (and the
      targets cleared) when the key is accepted.
- [ ] A Playground check reproduces both with `requestAnimationFrame` slowed in the page (as TASK-1068's proof did), red
      on the current b-ribbon.

## Out of scope

- The two-frame wait itself (it lets the panel re-render and rescale before the badges are placed).

## Human test plan

N/A: a timing window too short to hit by hand reliably; covered by the slowed-frame check.
