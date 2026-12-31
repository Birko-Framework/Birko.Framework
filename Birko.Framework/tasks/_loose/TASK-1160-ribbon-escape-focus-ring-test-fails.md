---
id: TASK-1160
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
# blocked: <reason> — set by /tasks block, never by hand; status stays as it is; /tasks unblock removes it
priority: P2
# assignee — one of: agent (default), unassigned, human, or an installed agent type's name; ai is read as agent, never written
assignee: agent
created: 2026-12-28
depends-on: []
blocks: []
findings: [FIELD-1160]
pr: null
github-issue: null
---

# RibbonTests.Escape_inside_a_collapsed_groups_flyout_closes_it fails (CI and locally)

## Context

Observed 2026-12-28: CI `build-and-test` failed on `8fb96d69` and `c5a3b0f9` with
`Birko.Xaml.Avalonia.Tests.RibbonTests.Escape_inside_a_collapsed_groups_flyout_closes_it`:
`Expected chunk.Classes.Contains(":focus-visible") to be True because after Escape the ring shows where focus went`
(TASK-103's keyboard focus ring). It passed on CI for `e917d266` and `721b9b78` earlier the same day.

Measured locally (Windows): it fails **every time**, run alone, at `c5a3b0f9` and also at `e917d266` (a temporary
worktree), so no commit of that day caused it; none of them touched `Birko.Xaml.*`. Avalonia is pinned (12.2.2), so a
floating package is ruled out. Not reproduced as a pass anywhere locally; the CI passes and failures alternate.

Also seen once on `8fb96d69`: `Birko.BackgroundJobs.Tests.Processing.FileJobLockProviderTests.The_os_frees_an_exclusive_handle_when_its_holder_is_killed`
failed (passed on the next run).

## Acceptance criteria

- [ ] Find why `:focus-visible` is missing after Escape (focus restore path, last-input tracking, timing) — measured, not
      assumed (rule 54); fix the control or the test; CI green on the test.
- [ ] Record whether the BackgroundJobs lock test is a separate flake.

## Outcome (2026-12-29): a test that depended on test order, fixed in the test

**Mechanism, measured:** the focus ring after Escape follows the ribbon's last-input flag, `Ribbon.s_lastInputWasPointer`, a
process-wide static (default "pointer") set by class handlers on every TopLevel's KeyDown / PointerPressed. The test focused
the flyout's button with `Focus(NavigationMethod.Tab)` (no input) and raised Escape by hand on the flyout content. Measured:
after that Escape the flag still read "pointer" (a hand-raised `KeyDown` does not run the TopLevel class handler, even
tunnelled; a headless `KeyPressQwerty` into the overlay popup did not either). So the ring depended on what an earlier test
left in the flag: run alone it failed every time (Windows), and on CI it passed or failed with test order (3 of 5 runs failed).

**Fix (test only):** the test now establishes the keyboard as the last input by real input at the window
(`KeyPress(LeftShift)`, the pattern `RibbonGalleryTests` already uses), as a keyboard user would have, before opening the
flyout. Run alone 3/3 green, whole suite 521/521 twice.

**Not changed, recorded:** whether a real Escape inside a *native* popup (a separate PopupRoot TopLevel in the desktop app)
updates the flag is the human test plan's question (the headless harness uses an overlay popup, where it did not); the
BackgroundJobs lock test (`The_os_frees_an_exclusive_handle_when_its_holder_is_killed`) failed once on CI and passed on every
run since: a separate, unreproduced flake, left as is (rule 54).

## Human test plan

In the Gallery: collapse a ribbon group, open its flyout with the keyboard, press Escape: focus returns to the group's
button with the focus ring visible.

## Sign-off

2026-12-31: the human test plan was run in the Birko.Xaml Gallery by the user, and passed.
