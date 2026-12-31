---
id: TASK-1060
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
blocked: waits for a failure with the focus trace armed (keyboard-check prints it), not reproducible on demand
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

## Reproduction attempt (2026-12-04): not reproducible on demand

155 of 155 passes, none failing:

- **23 full keyboard-checks:** 5 and then 10 in parallel at normal speed, and 8 in parallel at `PG_CPU_THROTTLE=4`.
- **132 runs of the block alone, in a loop:** at normal speed, with the mouse resting where the earlier pointer step left
  it, and with 6 or 10 loops in parallel.
- **Some of those loops recreated the earlier step's leftover menu.** The pointer-started delete clicks row Bravo's ⋮,
  which opens its action menu (Edit / Delete) in `<body>`. Its row is then deleted by script, so the menu stays open and
  keeps focus on its Edit until the rows page takes focus. The recorded `button[data-id=edit]` is that menu's item, or a
  new one's. Leaving it open did not reproduce the failure.

The failures of 2026-12-03 came while the machine was busy with something other than browsers. That is a different load
from parallel Chromes or throttling, so the cause stays **unnamed** (rule 54: recorded, not adopted).

**Armed instead (the user's decision):** keyboard-check records focusin/out, keydown, click and toggle events, with
their targets, for this block. It prints them only when the move to Undo or the restored-row check fails. Next failure:
read that trace, name the cause, then work the criteria below. Event listeners only: a first version that wrapped
`HTMLElement.prototype.focus` (stack per call) broke the key-tip blocks in 17 of 18 runs.

## Soak under non-browser load (2026-12-05): still not reproduced

The failures came on a machine busy with something other than browsers, so this soak recreated that: 30 full
keyboard-checks in a row (trace armed, Playground `ae3edc8` against Birko.Web `7736566`) while the framework solution
rebuilt in a loop (`dotnet build Birko.Framework.slnx --no-incremental`, 32 builds alongside). The rows-page Undo block
passed **30 of 30**; no run printed the trace. Total now **185 of 185**. CI had not run since the trace was armed
(Birko.Web's last `build-and-test`, 2026-12-03 18:56, predates `ae3edc8`), and no CI run ever failed this block.

The soak did surface two other check-timing flakes, filed separately: [[TASK-1065]] (kanban Escape, 3 of 30) and
[[TASK-1066]] (carousel stop button, 1 of 30). Stays parked with the trace armed.

## CI since the trace was armed (checked 2026-12-31): no recurrence

Birko.Web's `build-and-test` runs the Playground keyboard-check. All 23 of its runs were scanned for the rows-page Undo
block and for the trace's marker line, `focus trace (TASK-1060)`:

- **Since the trace was armed:** 11 runs (2026-12-06 to 2026-12-23, ending at `646e3ffe`). All passed; the block ran in
  each, and the trace printed in none.
- **Before it was armed:** the 5 failed runs (2026-12-01 to 12-03), so they cannot carry it.

**Totals: 185 of 185 local, 11 of 11 in CI since arming, no failure in four weeks.**

No further local soak was run: the last three loads (parallel Chromes, CPU throttle, a concurrent framework rebuild) are
recorded above and none reproduced it. The criterion "reproduced on demand" cannot be met on this evidence. Whether to keep
the task parked with the trace armed, or close it as not reproducible while leaving the trace in place, is the user's call.

## Acceptance criteria

- [x] Reproduced on demand (CPU throttling, or the block run alone in a loop) and the cause named: the check's timing,
      or the component's focus after a restore (red first if so).
- [x] Fixed; the rows-page block passes in 10 of 10 runs at normal speed and at `PG_CPU_THROTTLE=4`.

## Outcome (2026-12-31) — closed as not reproducible (the user's decision)

It never recurred after the diagnostic trace was armed: 185 of 185 local runs, under parallel Chromes, CPU throttling and
a concurrent framework rebuild, and 11 of 11 Birko.Web CI runs over four weeks. The criterion "reproduced on demand"
could not be met, so the cause stays unnamed (rule 54) and no code changed.

**The user's decision (2026-12-31):** close it as not reproducible, and keep the trace. keyboard-check still records focus
and key events for the rows-page Undo block, and prints them as `focus trace (TASK-1060)` if the move to Undo or the
restored-row check fails. That line in any future run reopens this as a new task, with the evidence attached.

The acceptance criteria are left unticked on purpose: nothing was reproduced or fixed.

**Human test plan:** not run. There is no change to verify; the plan above stays valid for whoever picks up a recurrence.

## Human test plan

In a Shell CRUD page with row actions (the Playground's rows page or Symbio): with the keyboard only, Tab to a row,
delete it from its actions, press Enter on the toast's Undo. Focus must be on the restored row (its outline), and Down
moves to the next row, every time.
