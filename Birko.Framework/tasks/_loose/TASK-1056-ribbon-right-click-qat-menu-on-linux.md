---
id: TASK-1056
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-03
depends-on: []
blocks: []
related: [TASK-1030]
findings: []
pr: null
github-issue: null
jira-key: null
---

# b-ribbon: right-clicking a command does not leave the Quick Access Toolbar menu open on Linux

## Context

Found by [[TASK-1030]]'s runner measurement (2026-12-03, run 47121040775): `keyboard-check.mjs` failed 20 of 20 on
GitHub's ubuntu runner and passes on Windows. After a right-click on a ribbon command (`page.mouse.click(…, { button:
'right' })`), the "Add to Quick Access Toolbar" menu is not there and focus is still on the command; the next steps then
fail on a missing button.

**Unconfirmed cause, to reproduce first:** Chrome on Linux and macOS fires `contextmenu` on mouse **down**, Windows on
mouse **up**. If b-ribbon opens its menu on `contextmenu` and then reads the right button's release (a `pointerup` /
`click` outside the menu, or a focus change) as dismissal, the menu opens and closes at once there. If so, a Mac or
Linux user cannot add a command to the Quick Access Toolbar with the mouse, which is a user-facing bug, not a CI one.
It may also be something else about the runner (headless Linux, no window manager); that is what reproducing settles.

`keyboard-check` is on build-and-test's local-only list until this is fixed, which keeps its other 260+ checks out of CI
too.

## Acceptance criteria

- [x] Reproduced, red first: by dispatching the Linux order (mouse down, `contextmenu`, mouse up) on Windows, or on
      Linux (WSL / a container), whichever shows it.
- [x] If it is the event order: the menu stays open after the release on every platform; Mac / Linux order covered by a
      check that runs on Windows too.
- [x] If it is the runner: why, recorded, and the check made to run there.
- [x] keyboard-check back in build-and-test's matrix, passing on the runner.

## Human test plan

On a Mac (or Linux) with a mouse: in an app with a b-ribbon and a Quick Access Toolbar (the Playground's ribbon), right-click
a command. The "Add to Quick Access Toolbar" menu must stay open; choosing it adds the command to the toolbar.

## Outcome (2026-12-03)

- **Cause, confirmed:** the Quick Access menu is an auto popover. Linux and macOS (Ctrl+click too) fire `contextmenu` on the
  button going **down**, so `b-ribbon` opened the menu while the button was held; the release then completed a press that
  had started outside the menu, and the browser light-dismissed it. Windows fires `contextmenu` after the release, so
  nothing closed it there. A real bug for every Mac and Linux user with a mouse, not a CI artifact.
- **Reproduced on Windows, red first:** keyboard-check plays the Linux order (a real right press, `contextmenu` with
  `buttons: 2`, a real release; the browser's own later `contextmenu` held back): failed with the runner's exact symptom
  (no menu, focus still on the command).
- **Fix:** `contextmenu` carries `buttons`, non-zero exactly when a button is still held. Then the menu opens once that
  button is released (`pointerup` / `pointercancel`, after the browser's own handling); with none held (Windows, the menu
  key, Shift+F10) it opens at once, as before.
- **Tests:** keyboard-check 265 / 265, three runs; full verify 0 failing; ribbon-a11y, ribbon-mixed, contextual-ribbon,
  category-ribbon, rerender-leak pass. keyboard-check is back in build-and-test's matrix (21 checks); the runner confirms
  it on the push.
- Birko.Web branch `task/TASK-1056`; the Playground check is committed on merge.

- Signed off by the user on 2026-12-03.
- Confirmed on the runner: the push's CI ran the right-click steps green; one other keyboard-check line (after Undo, focus on the page) had never run on Linux and failed on a race in the check (read before the restore moved focus). Fixed in the Playground (fa18661: wait until focus leaves the toast and <body>; the restored-row wait 3 s); the rerun of build-and-test was green, 23 of 23 jobs. CPU-throttled key-tip fragility filed as TASK-1058.
