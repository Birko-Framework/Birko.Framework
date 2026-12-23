---
id: TASK-1117
parent: null
feature: null
status: done
priority: P3
assignee: ai
created: 2026-12-23
depends-on: [TASK-106]
blocks: []
related: [TASK-106]
findings: []
pr: null
github-issue: null
jira-key: null
---

# Document the `::part` convention and the catalogue's existing parts

## Context

[[TASK-106]] decided (the user, 2026-12-23) that `::part` is documented API, allowed narrowly: on an interior node a
consumer has a real need to style (a container, a form control's native input), named by the node's role in
kebab-case, listed in the README beside the component's CSS custom properties, styled from the page's own styles (a
page's shadow root reaches one boundary; the document stylesheet does not), no `exportparts`. Existing parts are kept:
`b-sortable-list` (scroll, items, empty, handle, remove), `b-carousel` (arrow prev, arrow next), `b-level-meter`
(meter), `b-sidebar` (brand).

## Acceptance criteria

- [x] Birko.Web.Components CLAUDE.md states the convention (eligible nodes, naming, where parts are listed, the
      one-boundary reach and that a page styles them from its own styles) and that a part is permanent API.
- [x] The README lists each existing part under its component, with a one-line example from a page's styles.
- [x] The existing names checked against the rule; any that do not fit (e.g. `arrow prev` is two parts on one node,
      which is fine, but say so) are recorded, not renamed silently.
- [x] A Playground check that each documented part exists on its component, so a refactor that drops one fails.

## Outcome (2026-12-23)

**Docs.** README § *Styling inside a component: `::part`* (under Design tokens): parts are permanent API, written in the
styles of the page that renders the component (one boundary; the document stylesheet does not reach, measured), no
`exportparts`, a table of every part, and the rule for a new one. A **Parts** line under `b-sortable-list`,
`b-level-meter` and `b-sidebar`; **`b-carousel` has no README section at all**, so its parts are in the table only
(found, not fixed: a carousel section is its own docs gap). Components CLAUDE.md § *`::part` is narrow, documented API*
states the rule beside the other conventions.

**The existing parts, complete** (searched markup and `setAttribute('part', …)`; the grep in TASK-106 had missed `row`):
`b-sortable-list` scroll / items / empty / row / handle / remove, `b-carousel` arrow + prev / next, `b-level-meter`
meter, `b-sidebar` brand. **Checked against the rule:** all are role names in kebab-case; `arrow prev` is two role names
on one node (fine, documented). **Recorded, not renamed:** `handle`, `remove` and the arrows are buttons, outside the
eligible kinds (containers, a control's native input); kept as decided, and a new part on an interactive control needs
the same case made.

**Pinned:** Playground `parts-smoke` (new, in `verify`): every listed part exists on its component, and a `::part`
rule in a page-shaped host's own styles reaches a part while the document stylesheet does not. **6/6**; with
`b-sidebar`'s part renamed in a throwaway worktree, **5/6** ("missing brand"). `verify` 0 failing; Playground `tsc` clean.

Closed 2026-12-23 on the user's sign-off (merged).

## Human test plan

N/A — documentation and an automated check.
