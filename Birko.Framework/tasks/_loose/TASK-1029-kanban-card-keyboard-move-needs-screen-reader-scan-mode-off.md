---
id: TASK-1029
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
# blocked: <reason> — add this line while the task is blocked, keeping its status; /tasks unblock removes it
priority: P2
assignee: unassigned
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

- [ ] With NVDA and with Narrator in their default modes, Tab to a card and Space picks it up; ↓ → Enter move and drop
      it, each announced (TASK-954's texts).
- [ ] The card is still read with its title; a card with controls still lets Tab reach them (TASK-958).
- [ ] No ARIA nesting error (an interactive role containing interactive controls), checked by the a11y checks in the
      Playground.

## Human test plan

1. NVDA (default browse mode) on the Playground kanban: Tab to Task A, Space, ↓, →, Enter: picked up, moved, dropped,
   each read out, with no mode switch.
2. The same with Narrator (scan mode on).
