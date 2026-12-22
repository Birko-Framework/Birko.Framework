---
id: TASK-1112
parent: EPIC-015
feature: FEATURE-015
status: done
priority: P3
assignee: ai
created: 2026-12-22
depends-on: [TASK-1110]
blocks: []
pr: null
github-issue: null
jira-key: null
---

# The TimePicker's border and dividers match the theme

## Context

Seen while fixing TASK-1110: the TimePicker kept Fluent's resting look, a dark border (`#99000000`, `#99FFFFFF` in dark),
a translucent background, 3 px corners and grey dividers between hours and minutes, while the CalendarDatePicker beside it
and every other Birko input use `BBorderBrush` / `BBgBrush` / `BRadius`. The user's decision (FEATURE-015 D16): match the
theme.

## Acceptance criteria

- [x] Border, background and corner radius resolve to the Birko tokens, in light and dark.
- [x] The dividers between hours / minutes / period use `BBorderBrush`.
- [x] A test fails on the old look; the one screenshot with a TimePicker is re-baselined after a look.

## Human test plan

- [x] (passed 2026-12-22, by the user) In the gallery (Forms & data), the Time and Date + time pickers have the same light border and rounded corners as the date pickers beside them, in light and dark.

## Outcome (2026-12-22)

`Inputs.axaml`'s TimePicker ControlTheme sets `Background`, `BorderBrush`, `CornerRadius` to the tokens, as the
CalendarDatePicker theme does; Fluent's template binds its button to those. The dividers needed more: Fluent's template
sets their `Fill` itself, and a template value outranks a plain style (the first try left them `#33000000`), so their
style carries an always-true `:not(.BKeep)` condition, which runs at trigger priority. The comment says why.

`FormFieldTypesTests.A_time_picker_uses_the_theme_border_and_surface` (Light, Dark): border, background, radius 6, the
divider. Without the change both fail (border `#99000000` / `#99FFFFFF`). `datetime-fields.png` re-baselined after a
look; 461/461 twice.

Looked into, not a defect: the "14" in the date+time picker reads red in the screenshot. Its foreground is the same
`#0F172A` as the "9"; the red is sub-pixel anti-aliasing on thin strokes in the capture.
