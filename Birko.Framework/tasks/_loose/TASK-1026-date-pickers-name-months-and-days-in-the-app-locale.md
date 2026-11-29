---
id: TASK-1026
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
# blocked: <reason> — add this line while the task is blocked, keeping its status; /tasks unblock removes it
priority: P2
assignee: unassigned
created: 2026-11-29
depends-on: []
blocks: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# The date pickers name months and days in English whatever the app's locale

## Context

Found at TASK-782 (2026-11-29), which shipped Slovak and Czech `bwc.*` bundles and was asked to record what those
bundles do not reach. `b-date-picker`, `b-datetime-picker` and `b-date-range-picker` take their month names and day
headers from hard-coded English arrays (`MONTH_NAMES`, `DAY_HEADERS`), unless the app calls the picker's static
`setLocale({ months, days })` or sets `label-months` / `label-days` on each instance. No `bwc.*` key drives them, so an
app switched to Slovak still shows "January" and "Mo Tu We".

Symbio works around it in its `app.ts`: it parses JSON arrays out of its own `bwc.datePicker.months` / `days` strings
and calls `BDatePicker.setLocale` on every locale change. Those keys are not the library's (the library's bundle has no
`bwc.datePicker.*`), and only `BDatePicker` gets them: Symbio's datetime and date-range pickers stay English.

## Change (sketch)

Default the names to `Intl.DateTimeFormat` in the i18n locale (`getI18n().locale`), so every picker follows the app's
language with no setup; keep `setLocale` and the `label-*` attributes as overrides. Watch for: standalone month forms
(Slovak "január", not the genitive "januára"), capitalisation (Intl gives "po", "ut"), the week starting on Monday as
now, and a re-render on `setLocale` of the i18n instance.

## Acceptance criteria

- [ ] With the app in `sk` / `cs`, all three pickers show Slovak / Czech month names and day headers, with no
      `setLocale` call and no `label-*` attribute
- [ ] Switching the app's locale re-renders an open or closed picker in the new language
- [ ] `setLocale` and `label-months` / `label-days` still win
- [ ] English output unchanged
- [ ] Symbio can drop its `syncDatePickerLocale` (told, not done here)

## Human test plan

On the Playground: Appearance → SK, open each of the three pickers, read the months (also in the month view) and the
day headers; CZ the same; back to EN.
