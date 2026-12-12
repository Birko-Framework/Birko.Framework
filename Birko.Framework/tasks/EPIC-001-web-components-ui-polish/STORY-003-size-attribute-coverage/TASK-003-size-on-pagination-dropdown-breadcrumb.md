---
id: TASK-003
feature: FEATURE-001
parent: STORY-003
status: done
priority: P2
assignee: ai
created: 2026-05-28
depends-on: []
blocks: []
pr: null
github-issue: null
jira-key: null
---

# size attribute on b-pagination, b-dropdown-menu, b-breadcrumb

## Context

The `size` convention is documented in `Birko.Web.Components/CLAUDE.md` (five categories: vertical-footprint / text-scale / width / shape-weight / inline-chip). `b-button` and `b-badge` are normalized. These three components still lack `size`.

## Acceptance criteria

- [x] `b-pagination` accepts `size="sm"` and `size="lg"` (chip category)
- [x] `b-dropdown-menu` accepts `size="sm"` (text-scale category)
- [x] `b-breadcrumb` sized only if a concrete consumer use case appears; document the decision either way
- [x] Existing default size unchanged on all three
- [x] CLAUDE.md updated with the new variants

## Out of scope

- Adding `size` to other components without a use case

## Human test plan

_For behaviour that unit/AI tests can't fully cover (UI/UX, edge cases, system integrations, manual verification). A human or agent runs these steps at `/tasks close` time and when `/feature review` checks the feature._

- [ ] Render `b-pagination` at `size="sm"`, default, and `size="lg"` side by side and confirm the chip proportions scale sensibly (no clipped numbers or misaligned arrows)
- [ ] Render `b-dropdown-menu` at `size="sm"` and confirm the trigger + menu items follow the text-scale category (font/padding shrink together, menu still readable)
- [ ] Confirm the **default** (no `size`) rendering of all three is pixel-unchanged from before the change (compare against current build)
- [ ] If `b-breadcrumb` sizing was implemented, verify the variant against its driving consumer use case; if it was skipped, confirm the deferral note is present in CLAUDE.md
- [ ] Verify in Chromium + Firefox

## Done (2026-12-12), signed off by the user with Birko.Web v0.5.24

The user previewed the before/after page (pagination sm / default / lg, the two menus) and widened the scope: the
menus inside other components and the data table's pagination take a size too. Birko.Web `bfb3ea7`:

- b-pagination `size` sm | lg (inline chip): sm 32 px row, 18x22 page buttons, 9.6 px text, b-select's sm picker;
  default unchanged (48 px, 21x22, 11.4 px); lg 55 px, b-button's default-size buttons (36x32), 12.3 px. It sets its
  children's own `size`, so `size` is observed; sm narrows the page buttons through `--b-button-padding-x` only.
- b-dropdown-menu `size="sm"` (text scale): items 19 px against 29, text and padding together; the trigger is the app's.
- Passing it on (the user's choice of attribute over tokens): b-data-table `menu-size` (bulk More, row actions) and
  `pagination-size`, b-app-shell `menu-size` (tenant switcher), b-ribbon `menu-size` (its own menus, a host CSS
  switch). The table and shell set a later change on the child directly instead of re-rendering.
- b-breadcrumb: no `size`, recorded in README and CLAUDE.md; no consumer asks for one.

Checks: Playground `size-check` 9/9 (2/9 on v0.5.23), in build-and-test's matrix; the shell's menu-size in
backport-smoke (fails on v0.5.23). Harness, ribbon, keyboard (266), table, device (340) and a11y checks pass.
The human test plan's Firefox step is not run: Chromium only so far.

Merged and tagged `v0.5.24` (Birko.Web merge `40c9160`); Playground `aeeae8f`.
