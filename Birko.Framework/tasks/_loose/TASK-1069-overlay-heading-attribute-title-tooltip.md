---
id: TASK-1069
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-05
depends-on: []
blocks: []
related: [TASK-580]
findings: []
pr: null
github-issue: null
jira-key: null
---

# b-modal, b-drawer and b-confirm-dialog take their heading from `title`, which every child shows as a tooltip

## Context

Requested for FlowerFurStudio's sign-in window (its TASK-026), pasted in by the user 2026-12-05. `b-modal` read its
heading from the host's `title` attribute. A `title` on an element is also the browser's native tooltip, and every
slotted light-DOM child (and the shadow content) inherits it, so hovering any input, button or link inside an open modal
shows the heading: "Přihlášení" over the shop's form fields.

The same holds for `b-drawer` and `b-confirm-dialog`, and Birko.Web's own code set `title` on them: the Shell CRUD,
list, split and form-modal pages, the `dialogs` helpers (confirm, alert, prompt, choose, form) and `b-data-table`'s bulk
confirm. So every Shell modal in Symbio showed the tooltip too.

## Decision (the user's, 2026-12-05)

All three components plus the in-repo callers. Each component reads a new `heading` attribute (observed, wins over
`title`); `title` still sets the heading when `heading` is absent, documented as deprecated for the tooltip reason. The
in-repo callers move to `heading`. (The request's alternative, reading `title` and removing it from the host, was not
taken: `heading` is cleaner and needs no hidden mutation of the consumer's element.)

## Acceptance criteria

- [x] `b-modal`, `b-drawer`, `b-confirm-dialog`: `heading` sets the heading and the dialog's accessible name; `title`
      still works when `heading` is absent; `heading` wins when both are set.
- [x] Shell pages, `dialogs` helpers and `b-data-table` set `heading`, not `title`.
- [x] Docs: README, API.md, the component table and Recent Updates in Birko.Web.Components/CLAUDE.md say `heading`
      and why `title` is deprecated.
- [x] Playground `overlay-heading-check.mjs`: with `heading` nothing inside the dialog has a tooltip, on all three
      components and every dialogs helper; passes, and is in build-and-test's browser-checks matrix.
- [x] FlowerFurStudio's `client/src/islands/login-modal.ts` sets `heading` (its session; told 2026-12-06, once
      this was on Birko.Web main; the change itself is tracked there).

## Human test plan

In the Playground (or FlowerFurStudio's sign-in): open a modal set with `heading`, hover a field, a button and a link
inside it. No tooltip appears; the heading reads as before. In Symbio, open any Shell page's New/Edit modal and hover a
field: no tooltip.

## Done (2026-12-06, Birko.Web v0.5.19)

Signed off by the user in the browser (the new modals show no tooltip on hover). Birko.Web `76f6135` + `a515eef`
(CHANGELOG, versions), merged as `b009853`, tagged `v0.5.19`; Playground `8236c67` (overlay-heading-check 18/18 on the
fix, 7/18 on v0.5.18; locale-switch-check reads `heading`). Not pushed yet: the Playground goes up with Birko.Web, whose
browser-checks matrix runs the new check from the Playground's `main`. Type-check not run locally (no `tsc`); CI runs it
on push.
