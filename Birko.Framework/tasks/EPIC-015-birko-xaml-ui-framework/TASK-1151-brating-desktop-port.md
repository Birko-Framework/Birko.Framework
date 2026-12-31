---
id: TASK-1151
parent: EPIC-015
feature: FEATURE-015
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
priority: P2
assignee: ai
created: 2026-12-24
depends-on: []
blocks: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# BRating: the desktop port of the web star rating, for Latent

## Context

FEATURE-015 D19 (the user, 2026-12-24). Latent's photo workspace (its FEATURE-001) needs a star rating; Birko.Web has `b-rating` (TASK-579, a form-associated star-rating input; TASK-592, its icon slot) and Birko.Xaml has none (PARITY.md: `b-rating | missing`). Ordered after the defect queue (the user's order, 2026-12-24); Latent builds a thin local stand-in meanwhile.

## Acceptance criteria

- [ ] `BRating` in Birko.Xaml.Avalonia mirroring `b-rating`'s API (value, maximum, read-only, clearing, the icon), Birko tokens, the focus ring
- [ ] Keyboard and pointer input, with tests
- [ ] A gallery page and screenshot baselines
- [ ] PARITY.md's `b-rating` row set to built (its parity test passes)

## Outcome (2026-12-29)

**What was built.** `BRating` (`Birko.Xaml.Avalonia/Controls/BRating.cs`), the desktop twin of the web's `b-rating`:
- A drawn, focusable `Control` with a default theme in `Inputs.axaml`: the Birko focus ring, the cursor, and its natural
  size.
- API: `Value` 1–`Maximum`, or 0 for no rating. The value is kept raw and read through `EffectiveValue`, so a value set
  before a larger maximum is not lost, as on the web.
- `Maximum` 1–10, else 5. `IsReadOnly`: no tab stop, no input, no hover.
- `Icon`: a 24 x 24 geometry, the web's star by default. `StarSize`: the `BSpaceXl` token.
- `FilledBrush` (`BRatingColorBrush`, the `--b-rating-color` token) and `EmptyBrush` (`BTextSecondaryBrush`). Disabled is
  drawn at `BDisabledOpacity`.
- Input as the web's radio group: Right / Down next, Left / Up previous, wrapping round; Home / End; Space from no rating.
  A click picks, and hovering previews the star and every star before it.
- `ValueChanged` (routed, old and new value) is raised on a user pick only. As on the web there is no clearing gesture:
  clearing is `Value = 0`.
- Automation: a slider named "Rated 3 of 5" / "Not rated", settable through `IRangeValueProvider`; an image when
  read-only.

**Judgement calls**
- *No user clear gesture*, to keep parity with the web, whose radios cannot be unchecked.
- *Natural size.* A stretched rating had dead space past the last star; measured, the first test found 380 x 100 bounds.
- *Text in English literals*, as the other desktop controls' accessible names.

**Tests.** `BRatingTests`, 9 cases, input through real headless keyboard and mouse:
- the maximum / value rules;
- token sizing;
- the keyboard (every key, the wrap, reports of picks only);
- a click pick and the gaps between stars;
- read-only and disabled;
- accessibility;
- the focus ring;
- two screenshot baselines, `rating.png` and `rating-dark.png`, reviewed (empty, 3, read-only 4, disabled 2, 7 of 10,
  heart icon; dark).

Results:
- Breaking the wrap-around (a clamp) fails the keyboard test.
- The suite's own rule caught the dark capture not restoring Light in a `finally`; fixed.
- Whole Avalonia suite: 530/530, twice.

**Also**
- PARITY.md: `b-rating` is now `built`; the parity tests pass.
- Docs: Birko.Xaml.Avalonia `CLAUDE.md` and `README.md`, `docs/xaml.md`.
- Gallery: a Rating card in the Forms section with a pick log (the Birko.Xaml.Gallery repo).

**Recorded, not fixed.** The Gallery's `--screenshots` mode hangs locally (5 minutes, no output) with or without the new
card. It predates this task, and the cause is not investigated.

Human test plan not yet run: status `verify`.

## Human test plan

1. Open the Birko.Xaml gallery page for the control in light and dark themes and check it matches the web counterpart.
2. Use it with the keyboard only (focus ring, arrows, Enter/Space) and with the mouse.

## Sign-off

2026-12-31: the human test plan was run in the Birko.Xaml Gallery by the user, and passed.
