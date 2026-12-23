---
id: TASK-1117
parent: null
feature: null
status: todo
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

- [ ] Birko.Web.Components CLAUDE.md states the convention (eligible nodes, naming, where parts are listed, the
      one-boundary reach and that a page styles them from its own styles) and that a part is permanent API.
- [ ] The README lists each existing part under its component, with a one-line example from a page's styles.
- [ ] The existing names checked against the rule; any that do not fit (e.g. `arrow prev` is two parts on one node,
      which is fine, but say so) are recorded, not renamed silently.
- [ ] A Playground check that each documented part exists on its component, so a refactor that drops one fails.

## Human test plan

N/A — documentation and an automated check.
