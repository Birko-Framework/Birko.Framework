---
id: TASK-1056
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: todo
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

- [ ] Reproduced, red first: by dispatching the Linux order (mouse down, `contextmenu`, mouse up) on Windows, or on
      Linux (WSL / a container), whichever shows it.
- [ ] If it is the event order: the menu stays open after the release on every platform; Mac / Linux order covered by a
      check that runs on Windows too.
- [ ] If it is the runner: why, recorded, and the check made to run there.
- [ ] keyboard-check back in build-and-test's matrix, passing on the runner.

## Human test plan

On a Mac (or Linux) with a mouse: in an app with a b-ribbon and a Quick Access Toolbar (the Playground's ribbon), right-click
a command. The "Add to Quick Access Toolbar" menu must stay open; choosing it adds the command to the toolbar.
