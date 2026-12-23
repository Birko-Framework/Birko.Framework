---
id: TASK-993
parent: STORY-038
feature: FEATURE-016
status: done
priority: P3
assignee: ai
created: 2026-11-26
depends-on: [TASK-599]
blocks: []
related: [TASK-599]
findings: []
pr: null
github-issue: null
jira-key: null
---

# Should the stronger danger / warning colours apply beyond badges?

## Context

Deferred from [[TASK-599]] by the user (2026-11-26, "lets defer it into separate task but for now B"). A phone check in
daylight found the danger and warning badges readable but subtle, and the user picked option B (a stronger tint and a
deeper text) for **b-badge only**, through its own `--b-badge-{danger,warning}-{bg,text}` tokens. The shared
`--b-color-{danger,warning}-light` / `-text` pair stayed as it was, and other components use it:

- `danger-light`: b-data-table, b-dropdown-menu (delete items), b-json-diff (removed lines), b-stat, b-sync-status,
  b-tree-menu
- `danger-text`: b-json-diff, b-kanban, b-stat, b-sync-status, b-tree-menu, shared-styles
- `warning-light`: b-markdown-editor, b-stale-banner, b-sync-status
- `warning-text`: b-json-diff

So a danger stat, a stale-data banner or a removed diff line can now look calmer than a danger badge next to it.

## Decide

- Move the shared pair to B's values everywhere (badges then fall back to it and the badge tokens can go), or
- keep the shared pair calm for large areas (banners, diff lines, row highlights) and strengthen only the small
  "status" elements (stat, sync status, kanban markers), or
- leave it: badges are the alarm, the rest is context.
- Also weigh D's extra cue from the TASK-599 options page: a border in the full hue and a shape (▲ / ●), which survives
  sunlight and colour blindness; and the Avalonia badge, which has no danger / warning variant at all yet.

Show the affected components before and after, in light and dark, before changing anything (a visible change).

## Acceptance criteria

- [x] The user's decision recorded here, with why the others lost.
- [x] Built as decided in tokens.json (generated, never hand-edited CSS), with the contrast gate green.
- [x] A Playground check that pins the decided colours on each affected component, red before.

## Decision (2026-12-23, the user): small status elements strong

Shown first as a preview of the real components, recoloured through the tokens, light and dark, three columns (leave /
small status elements strong / strong everywhere) plus D's border-and-shape mock. **The user picked B:** a small status
marker uses the badge's stronger pair; a large area keeps the shared calm one. **Why the others lost:** *leave* keeps a
danger stat chip, which is badge-sized, as easy to miss in daylight as the badge was before TASK-599; *everywhere* makes
banners, diff lines and highlighted rows saturated, louder screens for elements already visible by their size. **D**
(a full-hue border and a shape) was filed on its own, with the desktop badge's missing variants: [[TASK-1118]].

**Measured scope, which the list above overstated:** `b-sync-status`'s chips already used the badge pair (TASK-994), so
the only small status marker left on the calm pair was **`b-stat`'s negative delta chip**. `b-kanban`'s one danger use is
the dashed outline round a column refusing a drop: a line round a large area, and the badge's dark-theme text (#fecaca)
would turn it pale, so it stays.

## Outcome (2026-12-23)

`b-stat` `.negative` paints `var(--b-badge-danger-bg, var(--b-color-danger-light))` /
`var(--b-badge-danger-text, ...)`, as `b-sync-status` does. **No token changes**: the badge pair (TASK-599, AA already
gated) is reused, and the shared `--b-color-{danger,warning}-{light,text}` keep their values, so nothing is regenerated.
README (b-badge's paragraph) states the rule.

**Pinned:** Playground `device-fix-check`, new section "Small status elements read like the badge of the same meaning;
large areas stay calm", five themes: a negative `b-stat` chip paints exactly the danger badge's colours rendered beside
it, and the stale banner keeps the shared warning tint (the other half of the decision). **350/350; 348/350 on main**:
light and dark failed (`#ca2323 on #fee2e2` and `#f87171 on #3f1d1d`, the calm pair); neon, finstat and inverse pass on
both, since their badge pair is their shared pair.

## Out of scope

- The badge itself: decided in TASK-599.

## Human test plan

- [x] (passed 2026-12-23, by the user, on a phone in daylight: the stat chips read like the danger badge, banner and diff stay calm) On a phone in daylight, both themes: a stale banner, a danger stat and a JSON diff with removed lines next to a danger
      badge; the result reads as intended by the decision.
