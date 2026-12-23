---
id: TASK-1118
parent: STORY-038
feature: FEATURE-016
status: done
priority: P3
assignee: ai
created: 2026-12-23
depends-on: []
blocks: []
related: [TASK-599, TASK-993]
findings: []
pr: null
github-issue: null
jira-key: null
---

# Danger and warning status markers: a full-hue border and a shape, and the desktop badge's variants

## Context

Filed by the user's decision on [[TASK-993]] (2026-12-23), from option D of TASK-599's options page and TASK-993's
preview: besides colour, a danger or warning marker gets a **border in the full hue** and a **shape** (▲ danger,
● warning), which survive sunlight and colour blindness, where a tint alone does not. The preview mock:
`background #fecaca, text #a11a1a, border 1px #dc2626, "▲ Overdue"` and `#fde68a / #7c3a03 / #d97706, "● Due soon"`.

The small status markers are what TASK-993 settled: `b-badge` danger / warning, `b-sync-status`'s chips, `b-stat`'s
negative delta chip. The desktop's badge (Birko.Xaml.Avalonia) has no danger / warning variant at all yet (noted in
TASK-993), so the same decision has nothing to land on there.

## Decide before building (show a preview first: a visible change)

- Which markers get the cue: badges only, or every small status marker above.
- The shape: a glyph in the text (screen readers would read it, so `aria-hidden`), or a CSS shape; on by default or
  opt-in (`b-badge` with `icon`?), and how it sits with an existing icon slot.
- The border: the full hue (`--b-color-danger` / `--b-color-warning`) in light and dark, through tokens.

## Decision (2026-12-23, the user): a border, no glyph

A preview in the real token colours, light, dark and greyscale, showed three options: A border only, B border + shape
always, C border always and shape opt-in. Asked why badges need a glyph at all, the honest answer was that they do not
have to: the text names the state, which is what WCAG 1.4.1 asks; a glyph only helps telling severity apart without
reading, and the mock's mapping was backwards (a triangle conventionally means warning). **The user chose A, border
only.** The stat chip gets the border too (its ▲ / ▼ is the trend), and the sync chips keep their dot.

## Acceptance criteria

- [x] The user's choice recorded here, after a preview in light, dark and greyscale.
- [x] Built through tokens (tokens.json, generated), with the contrast gate green; no glyph.
- [x] Birko.Xaml.Avalonia's badge gains danger / warning variants with the same edge (PARITY.md row).
- [x] Playground and Avalonia checks pin the edge colour per variant and theme, and the size, red before.

## Outcome (2026-12-23)

**Tokens:** `--b-badge-danger-border` / `--b-badge-warning-border` = `var(--b-color-danger)` / `var(--b-color-warning)`
in the root sheet of tokens.json; `var()` resolves per theme, so each theme gets its own hue with no line of its own
(AXAML: light and dark #DC2626 / #D97706, finstat #F26D4F / #FAB921, neon its own). `generate`, `verify` (5 CSS + 6
AXAML match) and `contrast` (296 pairs) green.

**Web** (Birko.Web `task/TASK-1118`): `b-badge` danger / warning and `b-stat`'s negative chip draw a 1px **inset** ring
(`box-shadow`), so they keep their size; `b-sync-status`'s offline chip likewise, and its "not saved" button's real border
goes from a 30% wash (`--b-color-danger-alpha-border`) to the full hue. Playground `device-fix-check`, new section "Danger
and warning markers carry a full-hue edge, and keep their size": five themes, the ring in the theme's own hue on the
danger and warning badges and the stat chip, none on primary, a danger badge exactly as tall as a primary one.
**370/370; 355/370 on main** (the 15 ring checks; the size checks pass on both).

**Desktop:** `BBadgeDanger` / `BBadgeWarning` ControlThemes based on `BBadge` (whose template now binds `BorderBrush` /
`BorderThickness`, 0 by default): the badge pair, the full-hue border, padding one less so the size is BBadge's.
`BadgeVariantTests` (8: pair and edge in light, dark and finstat for both, the edge is the theme's full hue, same size as
BBadge and no edge on it). Avalonia suite **521/521**. PARITY.md row; the Xaml Gallery's badge card shows both.

**Found on the way:** the full suite failed on `ParityListTests` because TASK-052's `*.test.ts` were counted as web
pieces; fixed on its own as [[TASK-1119]] before any push.

## Human test plan

- [x] (passed 2026-12-23, by the user) On a phone in daylight, both themes: the danger and warning badges, the sync chips and the red stat chip have a thin
      full-colour edge; the other badges do not; all badges are the same height.
- [x] (passed 2026-12-23, by the user) In the Xaml Gallery, light and dark: the badge card's Overdue / Due soon have the edge and the size of NEW.
