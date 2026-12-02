---
id: TASK-1029
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
# blocked: <reason> — add this line while the task is blocked, keeping its status; /tasks unblock removes it
priority: P2
assignee: agent
created: 2026-11-29
depends-on: []
blocks: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# A screen-reader user cannot pick up a kanban card without turning scan mode off by hand

## Context

Found in TASK-954's Narrator test (the user, 2026-11-29). On the Playground's kanban, with Narrator on, Space on a
focused card did nothing: Narrator's scan mode keeps Space (its "activate" key) and the page never sees it. With scan mode
turned off by hand (Caps Lock+Space), Space, ↓, →, Enter work and every step is read out (TASK-954).

Cause: `b-kanban` renders a card as `role="listitem"` with `tabindex` (`Birko.Web.Components/src/data/b-kanban.ts`,
`renderCard`). A list item is not an interactive role, so neither Narrator nor NVDA switches to focus mode on it and
keys go to the screen reader. A blind user has to know to switch modes before the keyboard move exists at all.

## Options (to decide; preview first, this changes what a screen reader announces)

1. **An interactive role on the thing that is moved** (recommended): `role="button"` with
   `aria-roledescription` ("draggable card", from a new `bwc.kanban.*` key, with SK/CS) and the existing instructions
   via `aria-describedby`. Screen readers pass keys through on their own; this is the common accessible drag-and-drop
   pattern. A card with its own controls (Retry, TASK-946/958) cannot itself be a button with buttons inside, so there
   the role goes on a grip handle instead; that needs its own design.
2. `role="application"` on the board: every key reaches the board, but the reading keys stop working inside it.
   Usually advised against.
3. Keep the roles and document the mode switch. Costs nothing; nobody finds it.

## Acceptance criteria

- [x] With NVDA (measured, see below) and with Narrator (manual) in their default modes, Tab to a card and Space picks it up; ↓ → Enter move and drop
      it, each announced (TASK-954's texts).
- [x] The card is still read with its title; a card with controls still lets Tab reach them (TASK-958).
- [x] No ARIA nesting error (an interactive role containing interactive controls), checked by the a11y checks in the
      Playground.

## Human test plan

1. NVDA (default browse mode) on the Playground kanban: Tab to Task A, Space, ↓, →, Enter: picked up, moved, dropped,
   each read out, with no mode switch.
2. The same with Narrator (scan mode on).

## Implementation plan

Decided 2026-12-02 with the user: option 2, the board as `role="application"`, chosen over a grip handle per card.
Option 1 as written (a `role="button"` card) was measured against the code before the decision, and it would not have
worked:
- In browse mode NVDA turns Space on a button into a click, and a card click emits `card-click` (apps open the card),
  so Space would have opened the card instead of picking it up.
- The arrow keys stay with the reader in browse mode, so moving between cards (↑↓←→) never reached the board either.
- Every card already contains buttons (the toggle, the lane tag, an app's controls), which a button may not contain.

## Outcome (2026-12-02, Birko.Web branch task/TASK-1029 at d72b4c4, worktree `Birko/Web.worktrees/TASK-1029`, not merged)

- `b-kanban` (`_boardRole`, `_boardInstructions`):
  - The board, in both the plain and the rows layout, is `role="application"`.
  - It is named by `bwc.kanban.board` ("Kanban board" was hard-coded English) and described by
    `bwc.kanban.instructions`, both with en / sk / cs strings and `label-board` / `label-board-instructions` overrides.
  - A `disabled` board stays `role="group"`, so its content stays browsable.
- No ARIA nesting error: an application may contain interactive content; the cards keep `listitem` and their controls.
- **Tests:** Playground `keyboard-check` (commit 382e692) reads the board's role, name and description from Chromium's
  accessibility tree, and checks that a disabled board stays a group.
  - 256/256 on the branch; the application row FAILs on main.
- **Regression:** `verify.mjs` 0 failing; a11y-name 43, a11y-description, locale-keys 26/26, i18n-gaps 10/10,
  locale-switch 51/51, entry-points 433/433, ribbon-a11y 22/22; tsc clean on Core, Components and Shell.
- **Not verifiable by the agent:** NVDA and Narrator behaviour. The human test plan below decides it.
- Part of v0.5.13 (not pushed), per one tag per push.

## Measured with real NVDA (2026-12-02, the user's OK to install Guidepup and a portable NVDA 2026.3)

The agent drove NVDA in its default browse mode over the Playground kanban in headed Chrome. Guidepup recorded the
spoken phrases (script: the session scratchpad `sr-test/kanban-nvda.mjs`).

| Key | v0.5.12 (group) | the branch |
|---|---|---|
| Tab in | page title; the board not reached | "Kanban board. To do: Task A, 1 of 2. Arrow keys move between cards. …" |
| ↓ | reading cursor: "clickable, Task D"; focus stays | "Task D, 2 of 2, level 1" |
| → | reading cursor: "a" | "In progress: Task B, 1 of 1." |
| Space | nothing | "Picked up card: Task B. …" |
| ← while held | "T" | "Column To do, position 1." |
| Escape | nothing | "Drag cancelled." |
| Enter (another run) | | "Card dropped."; the card moved |

Found and fixed on the way (Birko.Web 3515fcc):
- **The focused card was never read on entry or on a column change.** NVDA read the board, or "In progress, list",
  but not the card.
  - The board now says the place itself (`bwc.kanban.focusPlace`, en / sk / cs): everything on entry from outside,
    the place on reaching another list, and nothing within one, where NVDA reads the card.
  - NVDA says either its own focus speech or the live region, never both. Written at once, the place replaced the
    board's name and instructions. Written 400 ms later, it was not read at all. Hence one message on entry.
- **Escape read the place instead of "Drag cancelled."** The board's own refocus after a move looked like a column
  change. That refocus is now flagged (`_refocus`).

Known, not the board's: on Tab out of the board, NVDA names the element *before* the board ("button, before") while
focus is on the one after. Once (1 of 3 runs) focus left the page. The same naming happens on a bare page with a plain
`role="application"` and no Birko code (measured), so it is NVDA's handling of application regions.

Automated (no screen reader) in Playground keyboard-check 1ecb82b: 7 TASK-1029 rows, 261/261. Regression: verify 0
failing, locale-keys 26/26, i18n-gaps 10/10, locale-switch 51/51, a11y-name 43, entry-points 433/433.

Narrator cannot be automated (nothing exposes its speech). It stays the user's manual test.

## Narrator, the user's tests, and the final shape (2026-12-02)

1. **First Narrator run (steps 1-10 passed):** with the place in a live announcement on entry, Narrator read the card
   (its own reading) and then the announcement, so the card twice. The user asked to avoid the doubling.
2. **Place moved into the board's description:** NVDA read it, but only once the description was kept current *before*
   focus arrives; written on focus, NVDA had already read the old one. Narrator then read only the card, with no board
   and no instructions (the user's second run).
3. **Final:** the description keeps the tab-stop card's place (for NVDA), and 500 ms after entry the board and its keys
   are announced live **without** the card (for Narrator).
   - NVDA ignores that late text: measured 3 of 3, plus one run where NVDA announced the window as the harness activated
     it.
   - The user's third Narrator run: the card once, then the board and instructions; steps 2-10 correct.

Signed off by the user on that run. Merged into Birko.Web as **v0.5.14** (merge 8f5c1b3, tag v0.5.14, local, not
pushed). v0.5.13 was already pushed, so this is a new version. On merged main: keyboard-check 264/264, verify 0 failing,
locale-keys 26/26, a11y-name 43, entry-points 433/433, tsc clean. Playground commits 382e692, 1ecb82b, 80ee756 and
f79a1df are local.
