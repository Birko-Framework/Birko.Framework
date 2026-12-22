---
id: TASK-1108
parent: STORY-048
feature: FEATURE-015
status: done
priority: P2
assignee: ai
created: 2026-12-22
depends-on: [TASK-095]
blocks: []
findings: [REVIEW-TASK-092-2]
pr: null
github-issue: null
jira-key: null
---

# Every screenshot test sets its own theme, so a baseline never depends on test order

## Context

Found by the code review of TASK-092 (2026-12-22) and checked against the code: the gate TASK-095 built compares
every capture with a Light (or explicitly Dark) baseline, but **10 capture methods never set a theme**. They render
under whatever the shared headless `Application` was left with, and several non-capture tests (`ControlThemeTests`,
`Tier1ControlTests`, `ThemeSystemTests`, ...) switch to Neon, Dark or Finstat and never switch back. Two capture loops
(`RibbonLayoutTests.Capture_layout_screenshots`, `RibbonToggleTests.Capture_toggle_screenshots`) switch to Dark and
restore Light only on the happy path, so a failing `Check` inside the loop leaves Dark set for the next test.

It has not failed yet because the run order has been stable (15+ green runs). Adding or renaming a test can reorder
the run, and then a screenshot fails with no Birko change: the false alarm that teaches people to distrust the gate.

The 10: `FormFieldTypesTests` (equalizer, datetime, multiselect/tags/file), `MobileShellTests`, `RibbonFieldTests`,
`RibbonGalleryTests`, `RibbonKeyTipTests`, `RibbonLauncherTests`, `RibbonQuickAccessTests`,
`ShellTests.Capture_shell_screenshot`.

## Acceptance criteria

- [x] Every method that calls `ScreenshotBaseline.Check` sets `Application.Current.RequestedThemeVariant` before its first `Check`.
- [x] A capture method that switches to a non-Light theme restores Light in a `finally`.
- [x] A test fails when a capture method is added without setting its theme (the convention is enforced, not remembered).
- [x] Proven: with a foreign theme left set before a fixed capture test, it still matches its baseline; without the fix, it does not.
- [x] The suite stays green; no baseline changes.
- [x] The test project's CLAUDE.md states the rule.

## Human test plan

N/A — fully covered by automated tests.

## Implementation plan

Not drafted: one test project, the work is listed in the criteria.

## Outcome (2026-12-22)

The ten capture methods set Light as their first line; `RibbonLayoutTests.Capture_layout_screenshots` and
`RibbonToggleTests.Capture_toggle_screenshots` run their Light/Dark loop in a `try` and restore Light in a `finally`.

Two tests in the new `ScreenshotThemeTests`:
- `A_capture_matches_its_baseline_whatever_theme_the_previous_test_left` leaves Neon set and runs
  `FormFieldTypesTests.Capture_equalizer_screenshot`. Before the fix it failed with 57,200 of 57,200 pixels differing;
  after it, it passes.
- `Every_capture_method_sets_its_theme_before_it_checks` reads the test sources, finds every method calling
  `ScreenshotBaseline.Check` (it must find more than 30), and fails on one that sets no theme before its first `Check`, or
  switches away from Light without a `finally`. Before the fix it listed exactly the 12 methods above; after it, none.
  Its first version flagged `BlocksTests`' drawer falsely: the "not Light" lookahead backtracked over the space after
  `=`; anchored at `=` instead.

Split: both new tests fail without the fix (2/2), both pass with it. Contract pins: none; the suite's other 454 tests
neither depend on the fix nor prove it.

Also removed: seven unused `var dir = ...BIRKO_SHOTS...` lines left in ribbon capture methods, which TASK-095 meant to
remove with the rest.

Verified: three full runs 456/456 (454 + the two), no baseline changed. Tests-only change: no Recent Updates entry.
