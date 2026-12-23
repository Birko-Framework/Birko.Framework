---
id: TASK-954
parent: EPIC-001
feature: FEATURE-001
status: done
priority: P2
assignee: ai
created: 2026-11-21
depends-on: [TASK-947]
blocks: []
findings: [FIELD-055]
pr: null
github-issue: null
jira-key: null
---

# `b-kanban`: picking up and moving a card by keyboard is never announced

## Context

Found while building [[TASK-947]], 2026-11-21, and measured in the Playground (Birko.Web task/TASK-947 build):
`_startKeyboardDrag` and `_keyboardMoveCard` set the `_liveText` field but do not re-render or write the live region,
so its text stays as it was. Measured: after Space (pick up) the live region is empty; after ↓ it is still empty;
after → it reads "Column: In progress, position: 2" (that path now writes the region directly, since TASK-947); after
Escape it reads "Drag cancelled." (that path re-renders). A screen-reader user is told nothing when picking a card up
or moving it within a column.

The board's own announcements are also hard-coded English ("Picked up card: …", "Card position: …", "Column: …",
"Card dropped.", "Drag cancelled."), unlike the `bwc.kanban.*` strings TASK-947 added.

## Acceptance criteria

- [x] Every keyboard step (pick up, ↑/↓, ←/→, drop, cancel) writes its announcement to the live region at once.
- [x] Those announcements go through `bwc.kanban.*` keys with the current English as the fallback, in `en.json`.
- [x] A Playground check reads the live region after each step; it fails before the fix.

## Out of scope

- The wording of the announcements beyond moving them to keys.

## Human test plan

1. With NVDA (or Narrator), Tab to a card on the Playground's kanban, press Space, ↓, →, Enter: each step is read
   out (picked up, the new position, the new column, dropped).

## Evidence (2026-11-29)

Birko.Web `task/TASK-954` @ `68aeae9` (worktree `C:\Source\Birko\Web-TASK-954`), in v0.5.11; not merged until
sign-off. Playground `fc7615a`.

- **What was still broken on v0.5.10:** ↑/↓ and ←/→ had written the region at once since TASK-947 / TASK-949 (`_say`),
  and Escape re-rendered. Pick-up set `_liveText` only (region empty). Drop set it after the move's re-render, so the
  region kept the last move's text.
- **Fix:** every step goes through `_say`, the drop after the move. The four fixed English texts become
  `bwc.kanban.pickedUp` (`{card}`), `inColumn`, `dropped` and `cancelled`, with `label-*` overrides.
- **Check:** backport-smoke reads the region synchronously after Space, ↓, →, Enter, Escape, again after the render,
  and with all four `label-*` set.
  - Full verify on the branch: backport-smoke 505/505. On main exactly pick-up, drop (twice) and the label row fail.
  - Run alone (`repeat-smoke`), backport-smoke's kanban keyboard rows fail on main and the branch alike: the page
    does not hold focus in that mode (the focus-flake group). The full verify is the gate.
- **At the v0.5.11 merge:** these four `en.json` keys need Slovak and Czech in TASK-782's bundles. locale-keys-check
  fails until they have them, as for TASK-602's dialog keys.
- **Open:** the human test (NVDA or Narrator).

## Human test run (2026-11-29, Claude in Chrome)

On the Playground built from `task/TASK-954`, real key presses on card Task A, with a MutationObserver on the board's
`aria-live="polite"` region. It received, in order:

1. Space: "Picked up card: Task A. Use arrow keys to move, Enter to drop, Escape to cancel."
2. ↓: "To do, High, position 1."
3. →: "Column: In progress, position: 1"
4. Enter: "Card dropped."

So each step reaches the live region. **Not covered:** whether a screen reader speaks it; that part needs NVDA or
Narrator. A nit seen here: the in-column and cross-column texts use different shapes ("To do, High, position 1." against
"Column: In progress, position: 1").

**Narrator (the user, 2026-11-29): all four steps were read out.** Narrator reads the focused card as "Task A Retry".
To get there, Narrator's scan mode had to be turned off by hand (Caps Lock+Space): in scan mode Narrator keeps Space for
itself and the card is never picked up. That is a separate defect, the card's non-interactive `role="listitem"`, filed
as [[TASK-1029]]. In plain Chrome, Tab from the card goes to its Retry and then out of the board (TASK-958, re-measured
2026-11-29). In the Narrator run the user heard the next Tab land on the demo controls; whether Narrator just did not
announce Retry is not established.

**Signed off by the user, 2026-11-29.** Ships in v0.5.11 with TASK-602, 605, 782.

**Merged 2026-11-29:** Birko.Web `1cfaa11`, tag v0.5.11 (local, not pushed).
