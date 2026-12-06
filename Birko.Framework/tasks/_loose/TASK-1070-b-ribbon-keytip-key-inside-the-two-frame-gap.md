---
id: TASK-1070
parent: null
feature: null
# status: verify | in-progress | verify | done | cancelled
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

- [x] A level change pending in a frame is cancelled when the mode ends or moves to another level before it runs (a
      generation counter: `_exitKeytips` and `_showKeytips` bump it), so a click in the gap leaves the mode off.
- [x] A key in the gap does not act on the old level: it is queued and replayed on the new level once it shows, as if
      the person had waited. **Escape in the gap** therefore goes back one level from the level it was heading for (A,
      Escape → the tab tips), not off as first written here: the defect was that it acted on the old level, and the
      command tips no longer appear after the mode ended.
- [x] Playground `keytip-gap-check.mjs` reproduces both with `requestAnimationFrame` slowed to 100 ms in the page: 4/15
      on Birko.Web v0.5.19, 15/15 on the fix. Tab, menu and Escape-out-of-menu gaps; in build-and-test's matrix.

## Out of scope

- The two-frame wait itself (it lets the panel re-render and rescale before the badges are placed).

## Human test plan

N/A: a timing window too short to hit by hand reliably; covered by the slowed-frame check.

## Done (2026-12-06, Birko.Web v0.5.20)

Birko.Web branch `task/TASK-1070` `b396067` (`_keytipAfterFrames` replaces the four `requestAnimationFrame` level
changes and the Escape-out-of-menu one); Playground `6202b20`. On the fix build: keyboard-check 266/266 (also 266/266
with frames slowed to 100 ms), ribbon-a11y 22/22, ribbon-mixed 18/18, category-ribbon 19/19, contextual-ribbon 13/13.
Type-check not run locally (no `tsc`); CI runs it on push.

Signed off by the user. Merged into Birko.Web main as `07b1a9d` (versions and CHANGELOG `f913f77`), tagged `v0.5.20`.
