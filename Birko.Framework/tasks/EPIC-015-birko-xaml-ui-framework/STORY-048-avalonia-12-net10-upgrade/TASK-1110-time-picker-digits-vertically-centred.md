---
id: TASK-1110
parent: STORY-048
feature: FEATURE-015
status: done
priority: P3
assignee: ai
created: 2026-12-22
depends-on: []
blocks: []
findings: [FIELD-1110]
pr: null
github-issue: null
jira-key: null
---

# The TimePicker's digits are vertically centred in the box

## Context

Reported by the user on 2026-12-22, while reviewing the gallery for TASK-092: the time pickers' hours and minutes sit at
the top of the box instead of the middle. **This is not from the Avalonia 12 upgrade.** The Avalonia 11.3.23 baseline
from TASK-095 (`datetime-fields.png` at 0ff62a13) shows the same thing.

Cause, measured in the visual tree: Fluent's TimePicker template stretches `PART_HourTextBlock` / `PART_MinuteTextBlock`
to the button's full height (36 px inside a 38 px box) and a stretched TextBlock draws its text from the top. Fluent's own
32 px height hid it; the Birko theme's `MinHeight = BControlMinHeight` (38) made it visible.

## Acceptance criteria

- [x] The hour / minute / period text is vertically centred in the TimePicker at the Birko control height.
- [x] A regression test fails without the fix.
- [x] Only the screenshot containing a TimePicker changes (`datetime-fields.png`), re-baselined after a look.

## Human test plan

- [x] (passed 2026-12-22, by the user) In the gallery (Forms & data), the Time and Date + time pickers show their digits in the middle of the box.

## Outcome (2026-12-22)

`Inputs.axaml`'s TimePicker ControlTheme centres the text blocks inside `PART_FlyoutButtonContentGrid`
(`VerticalAlignment = Center`); nothing else about the picker changes.

`FormFieldTypesTests.A_time_pickers_digits_are_vertically_centred` checks the geometry: each digit block sized to its
text and centred in its host. Without the fix it fails on the size (36 = the host); the centring check alone would pass,
since a stretched block's midpoint is the centre while its text draws at the top, so both stay. The gate flagged only
`datetime-fields.png` (481 pixels); looked at and re-baselined. 457/457 twice.

Seen, not changed: the picker's border is Fluent's darker one, where the Birko inputs use `BBorderBrush`. That is a
visible restyle, so it waits for the user's call (a preview first).
