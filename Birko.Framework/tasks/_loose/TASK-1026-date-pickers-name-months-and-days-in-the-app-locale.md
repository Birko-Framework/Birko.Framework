---
id: TASK-1026
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
# blocked: <reason> — add this line while the task is blocked, keeping its status; /tasks unblock removes it
priority: P2
assignee: agent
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

- [x] With the app in `sk` / `cs`, all three pickers show Slovak / Czech month names and day headers, with no
      `setLocale` call and no `label-*` attribute
- [x] Switching the app's locale re-renders an open or closed picker in the new language
- [x] `setLocale` and `label-months` / `label-days` still win
- [x] English output unchanged
- [ ] Symbio can drop its `syncDatePickerLocale` (told, not done here)

## Human test plan

On the Playground: Appearance → SK, open each of the three pickers, read the months (also in the month view) and the
day headers; CZ the same; back to EN.

## Implementation plan

Decided 2026-12-02 with the user, from a preview: capitalized names ("Január", "Po Ut St"), two-letter day headers,
Intl's short forms in the month grid. One helper, `Birko.Web.Components/src/inputs/calendar-names.ts`, read by all
three pickers at render time.

## Outcome (2026-12-02, Birko.Web branch task/TASK-1026 at 1d8bcd6, worktree `Birko/Web.worktrees/TASK-1026`, not merged)

- `calendarNames()` / `namesFor(locale)`: `Intl.DateTimeFormat` in `getI18n().locale`, cached per locale.
  - English is exactly the old arrays whatever the browser's ICU says (`en-GB` gives "Sept").
  - Months are the standalone form ("Január", not the genitive "januára"), and day headers are Monday first.
  - A locale Intl cannot answer for falls back to English.
- The three pickers default to it. `setLocale` and `label-months` / `label-days` still win, and supplied names keep the
  month grid's three-letter cut.
- **Found on the way:** the first three letters of the Czech long names give "Čer" for both June and July. The grid now
  uses Intl's short forms ("Čvn" / "Čvc"), which Chromium, Firefox and Node all return.
- **Tests:** Playground `date-picker-locale-check.mjs` (its commit 6c125d2, not pushed), its own page because it switches
  the global locale. It checks en → sk → cs → en: day headers, month header, month grid, the overrides.
  - 39/39 in Chrome and in Firefox; 11 FAIL against Birko.Web main d5587fb.
- **Regression:** Playground `verify.mjs` 0 failing checks, `locale-switch-check` 51/51, `entry-points-check` 433/433;
  tsc clean on Core, Components and Shell.
  - `cross-engine-check`'s Firefox run reports the 8 known XML-diff page errors present on main since before v0.5.11.
- **Docs:** Components README, API.md, CLAUDE.md; Birko.Web CHANGELOG `## Unreleased`.
- Symbio can drop `syncDatePickerLocale` once it takes the release (to be told at merge).

## Sign-off (2026-12-02)

- The user tested it on the Playground, and the agent checked it in the user's Chrome 158 (headed): all three pickers in
  sk / cs / en, the Czech month grid "Čvn" / "Čvc", the Slovak calendar with "Dnes" / "Vymazať". The user signed off.
- Merged into Birko.Web main as **v0.5.13** (merge 28cb237, tag v0.5.13, local, not pushed). On merged main, the
  Playground's `date-picker-locale-check` passes 39/39 in Chrome and Firefox.
- Symbio is told it can drop `syncDatePickerLocale`; that is Symbio's change.
