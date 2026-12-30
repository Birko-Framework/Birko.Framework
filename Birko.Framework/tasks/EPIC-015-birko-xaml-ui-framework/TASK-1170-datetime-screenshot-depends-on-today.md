---
id: TASK-1170
parent: EPIC-015
# status: todo | in-progress | verify | done | cancelled
status: todo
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

- [ ] The capture is independent of the current date, either by making the date picker's icon not depend on today in the
      test (a fixed "today", if the control exposes one) or by excluding the icon from the comparison. Whichever is chosen,
      a real change elsewhere in the frame still fails
- [ ] The baseline re-taken once, and passing on two different days (or with the clock moved)

## Human test plan

N/A — a test-stability fix, checked by the screenshot suite itself.
