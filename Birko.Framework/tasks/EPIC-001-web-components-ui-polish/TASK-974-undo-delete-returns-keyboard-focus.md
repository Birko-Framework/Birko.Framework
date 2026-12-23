---
id: TASK-974
parent: EPIC-001
feature: FEATURE-001
status: done
priority: P2
assignee: ai
created: 2026-11-24
depends-on: []
blocks: []
related: [TASK-545]
findings: []
pr: null
github-issue: null
jira-key: null
---

# Undo delete: keyboard focus falls to the page after Undo

## Context

Found on 2026-11-24 while running TASK-545's human test plan in Chrome with real keys, on the Playground's `?kb=1`
undo-mode page (Birko.Web v0.5.3). A keyboard user deletes a row from its row menu: the row goes and focus moves to the
toast's Undo, as TASK-545 designed. Pressing Enter restores the row, but the toast closes with focus inside it and
focus falls to `<body>`. The user is back at the top of the page and has to Tab through everything to return to the
table. TASK-545 says where focus goes when the delete starts, and nothing about where it goes after Undo or when the
toast closes while it holds focus.

The restore runs in `base-crud-page`'s `_restore` (Undo's `onClick`), followed by `_afterRestore`, which reloads the
table by default. So the restored row's controls are new elements, and focus cannot simply go back to the old ones.

## Acceptance criteria

- [x] After a keyboard Undo, focus lands on the restored row (its row menu or the row itself, whichever the table
      makes focusable), once the table has redrawn it.
- [x] If the restored row is not on screen after the reload (another page, filtered out), focus goes to the table, not
      to `<body>`.
- [x] When the toast closes on its own or by its × while it holds focus (no Undo), focus goes to the table, not to
      `<body>`.
- [x] A pointer user's focus is left alone, as at the start of the delete.
- [x] Playground check with trusted keys (`keyboard-check.mjs`), proven red against the current behaviour.

## Out of scope

- Where focus goes after a confirm-mode delete (no toast): not reported.
- The toast's screen-reader announcement (TASK-545's NVDA step).

## Implementation plan

1. Record in `_deleteWithUndo` that the delete came from the keyboard (it already reads `fromKeyboard`) and pass it on.
2. In `_restore`, after `_afterRestore(id)` resolves, when it came from the keyboard, focus the restored row's
   focusable control through the table (a method on the table that focuses a row by id, falling back to the table).
3. In the toast item, when it closes while it holds focus and nobody moved focus elsewhere, let the caller choose
   where it goes (a close callback or event); base-crud-page sends it to the table.
4. Extend `keyboard-check.mjs`'s TASK-545 block: after Enter on Undo, the active element is in the restored row; after
   a focused toast times out, it is in the table.

## Human test plan

1. In a consumer page with the undo opt-in, keyboard only: delete a row from its row menu, press Enter on Undo. Focus is
   on the restored row, and one Tab continues from there.
2. Delete again by keyboard, Tab from Undo to the toast's × and press Enter. Focus is in the table. (A toast holding
   focus does not time out, so the × is how it closes without Undo.)

## Evidence (2026-11-29)

Birko.Web `task/TASK-974` @ `dac8a4c` (worktree `C:\Source\Birko\Web-TASK-974`), in v0.5.11 with TASK-602, 605 and
782; not merged until sign-off. Playground `55c253d`.

- **Criteria 1 and 2 were already met** by TASK-989 (v0.5.5, filed after this task): a keyboard Undo puts focus on the
  restored row, else the table's tab-stop row, else the page. `keyboard-check` has covered it since.
- **Criterion 3, as it really is:** a toast holding focus never times out (its timer pauses on focus, WCAG 2.2.1),
  so the gap was its ×. Pressed from the keyboard, focus fell to `<body>` (measured on main).
  - `toast.show` options gain `onFocusLost`, called when the toast is removed while it holds keyboard focus
    (`:focus-visible`) and its action did not run, if focus would be lost.
  - `base-crud-page` passes `_focusTable` (factored out of TASK-989's fallback); new `b-data-table.focusTabStop()`.
- **Criterion 4:** a pointer click on × leaves focus where the browser puts it.
- **Check:** `keyboard-check` 254/254. On main exactly the × row fails (`body`). With the keyboard-only condition
  removed, exactly the pointer row fails (focus pulled to the page).
- **Regression:** toast-announce 7, escape-in-modal 27, undo-delete-smoke, toast-escape-smoke pass; Core, Components,
  Shell tsc clean.
- **Not covered:** a page whose rows are not focusable sends focus to the page itself, as TASK-989 decided, not into the
  table. The human test plan is open (keyboard, a consumer page with the undo opt-in).

## Human test run (2026-11-29, Claude in Chrome)

Real key presses in desktop Chrome, on the Playground built from `task/TASK-974` (`?kb=1` fixtures), focus read after
each step:

| Step | `ud-kb-rows-page` (rows open on click) | `ud-kb-page` (rows not focusable) |
|---|---|---|
| Row menu → Delete by keyboard | focus on the toast's Undo | focus on Undo |
| Enter on Undo | the restored row, ring visible; one Tab → its own ⋮ | the page (TASK-989); one Tab → New Item |
| Tab to ×, Enter | toast gone, row stays deleted, focus on the table row | toast gone, row stays deleted, focus on the page |

Both plan steps pass on the page that matches them. Sign-off is the user's.

**Signed off by the user, 2026-11-29.** Ships in v0.5.11 with TASK-602, 605, 782.

**Merged 2026-11-29:** Birko.Web `1cfaa11`, tag v0.5.11 (local, not pushed).
