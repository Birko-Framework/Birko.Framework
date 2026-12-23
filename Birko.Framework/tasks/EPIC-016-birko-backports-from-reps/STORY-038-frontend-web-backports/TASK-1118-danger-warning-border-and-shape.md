---
id: TASK-1118
parent: STORY-038
feature: null
status: todo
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

## Acceptance criteria

- [ ] The user's choices recorded here, after a preview in light and dark.
- [ ] Built through tokens (tokens.json, generated), with the contrast gate green; the shape hidden from screen readers
      where the text already says the state.
- [ ] Birko.Xaml.Avalonia's badge gains danger / warning variants with the same cue (PARITY.md row).
- [ ] Playground and Avalonia checks pin the border colour and the shape per variant, red before.

## Human test plan

- [ ] On a phone in daylight, both themes, and with a colour-blindness simulation (DevTools > Rendering): danger and
      warning markers are told apart by shape as well as colour.
