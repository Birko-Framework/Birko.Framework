---
id: TASK-1151
parent: EPIC-015
feature: FEATURE-015
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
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

## Human test plan

1. Open the Birko.Xaml gallery page for the control in light and dark themes and check it matches the web counterpart.
2. Use it with the keyboard only (focus ring, arrows, Enter/Space) and with the mouse.
