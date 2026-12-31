---
id: TASK-1170
parent: EPIC-015
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P3
assignee: ai
created: 2026-12-30
depends-on: []
blocks: []
related: [TASK-095, TASK-1169]
findings: []
pr: null
github-issue: null
jira-key: null
---

# The datetime-fields screenshot baseline changes every day

## Context

Found on 2026-12-30 while running the Avalonia suite for [[TASK-1169]]. `FormFieldTypesTests.Capture_datetime_fields_screenshot`
fails with 316 of 159 600 pixels differing (0.198%, the limit is 0.1%). It fails the same way with TASK-1169's change
reverted. The diff image marks only the calendar icons of the date pickers: the icon renders **today's day of the month**,
so a baseline taken on one day fails on the next. It passed on 2026-12-29. The test's own dates are fixed (2026-01-05).

It does not fail CI: the screenshot comparisons run on Windows only, and CI's build-and-test does not. It fails every local
full run on a day other than the baseline's, which trains people to ignore a red screenshot.

## Acceptance criteria

- [x] The capture is independent of the current date, either by making the date picker's icon not depend on today in the
      test (a fixed "today", if the control exposes one) or by excluding the icon from the comparison. Whichever is chosen,
      a real change elsewhere in the frame still fails
- [x] The baseline re-taken once, and passing on two different days (or with the clock moved)

## Outcome (2026-12-31)

**The cause.** The Fluent `CalendarDatePicker` template draws today's day of the month on its button: a `TextBlock` inside
`PART_Button`. This was measured by probing the visual tree; on the day of the probe it read "31". The control exposes no
"today", so the fix is in the test.

**The fix.** `FormFieldTypesTests.PinCalendarIconDay(root, day)` sets that `TextBlock` to a fixed day (5, the model's own
day) before the capture. It refuses by name when a picker has no `PART_Button` or no single day `TextBlock`, so a template
change in a future Avalonia cannot quietly turn the pin into a no-op. The icon is still drawn and compared; only its number
is fixed.

This was chosen over masking the icon out of the comparison: a mask would also hide a real regression in the icon.

**Baseline** re-taken once (`datetime-fields.png`). The old one read 22 on every icon, the new one reads 5. Nothing else
in the frame changed; the red "14" in the hour box was already in the old baseline.

**Proof.** The "two different days" criterion is shown by changing the pinned day, since the system clock was not moved:
- Pin removed: fails (today's 31 against the baseline's 5).
- Pin set to 17: fails.

So the comparison sees the icon, and the pin is what makes the frame independent of the date.

A real change elsewhere still fails:
- the selected date changed: 780 pixels, 0.489%;
- the "Date + time" label rewritten: 434 pixels, 0.272%.

A **contract pin, not evidence**: renaming the label "Date" to "Datum" passes, because it is under the comparison's existing
0.1% tolerance. That is the tolerance's design, not this change.

Avalonia suite: 538 of 538.

**Human test plan:** N/A — a test fixture fix, covered by automated tests.

## Human test plan

N/A — a test-stability fix, checked by the screenshot suite itself.
