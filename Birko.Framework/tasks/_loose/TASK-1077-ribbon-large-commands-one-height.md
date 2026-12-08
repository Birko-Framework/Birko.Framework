---
id: TASK-1077
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-08
depends-on: []
blocks: []
related: [TASK-123, TASK-122]
findings: []
pr: null
github-issue: null
jira-key: null
---

# A pinned large ribbon's panel changes height between tabs with and without split buttons, and the page moves

## Context

Symbio's report (symbio-8c), forwarded by birko-framework-0b on 2026-12-08 at the user's request. On a pinned ribbon at
`preferred-group-size="large"`, a tab whose large command is a split button measured a 97 px panel, a tab of plain
large commands 87 px (Symbio's tokens). The panel is content-sized (`--b-ribbon-panel-height` is only a ceiling), and a
pinned panel pushes the page, so crossing tabs (and hover preview) moved the page by 10 px. Reproduced in the
Playground: 91.9 against 85.9 px; a command with a menu (caret on its own line) was taller still (96.9).

## Decision (the user's, 2026-12-08)

Measured in the ribbon, not a CSS `min-height` from tokens: the large icon's and the arrow caret's line boxes come from
the font, which no token describes (an explicit line-height made the sum exact but moved icons by 5 px in the
Playground; a structural CSS twin still differed by 5 px). The ribbon renders the three large shapes (plain, split, menu)
with a real icon of its own in its existing probe, and every large command takes the tallest as `min-height`. The panel
stays content-sized and hover preview on a pinned ribbon stays (both the user's requirements).

## Acceptance criteria

- [x] On a pinned large ribbon, tabs with a split button, a menu or plain commands have one panel height, with the
      default tokens and with larger icon, text and spacing tokens.
- [x] Hover preview of another tab on a pinned ribbon kept, and it no longer changes the panel height.
- [x] A guard: Playground `ribbon-large-height-check` (4/4 on the fix, 1/4 on v0.5.21), in build-and-test's matrix.
- [x] Previewed and signed off by the user; Symbio told when it lands, to re-measure.

## Out of scope, noted

A mixed-size group (a large command beside medium ones) stacks three rows and stays taller than any large command
(Playground 113 against 97.6 px). Office makes a large command as tall as three rows; this task does not.

## Human test plan

Before / after pages: a pinned large ribbon with Split, Menu and Plain tabs; click and hover the tabs; the panel height
printed under the ribbon stays the same on the after page.

## Done (2026-12-08), signed off by the user

Previewed before / after (pinned large ribbon, Split / Menu / Plain tabs): before 91.9 / 96.9 / 85.9 px, after 97.6 on
all three. Birko.Web `f81412d` + the version commit, merged and tagged `v0.5.22`; Playground `09249d7`. Ribbon checks on
the fix: keyboard 266, mixed 18, a11y 22, category 19, contextual 13, keytip-gap 15. Symbio told.

Re-measured by Symbio's session in its dev UI (pinned ribbon, hovering across tabs): the panel is 99 px on all 6 module tabs and the order contextual tab, where it was 97 against 87 px.
