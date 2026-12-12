---
id: TASK-1090
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-12
depends-on: []
blocks: []
related: [TASK-139]
findings: [FIELD-1090]
pr: null
github-issue: null
jira-key: null
---

# An OFF b-switch is invisible on a white card

## Context

Reported by the user from Symbio on 2026-12-12 (symbio-8c, forwarded by birko-framework-0b): on Symbio's tenant
settings (`#/users/settings`, light theme) the "Show the phone on the storefront" and "Prices include VAT" switches
cannot be seen when OFF; only ON (primary blue) shows.

Measured: the OFF track is `var(--b-bg-tertiary)` = `#f1f5f9` with no border, 36×20 px, on a white `b-card`:
**1.07:1**. The thumb is white with only a small shadow. WCAG 1.4.11 asks 3:1 for what identifies a control and its
state. Dark theme: `#334155` on `#1e293b` (elevated card) is about 1.5:1.

Noted, not in scope unless asked: the unchecked `b-checkbox` border is `var(--b-border)` = `#e2e8f0`, about 1.2:1 on
white.

## Acceptance criteria

- [x] The OFF switch (track or its outline, and the thumb's position) has at least 3:1 against the surface it sits on,
      in the light and dark themes; ON unchanged.
- [x] Disabled stays distinguishable from OFF.
- [x] The look was previewed and chosen by the user before the component changed.
- [x] No token was added: option A uses `--b-text-muted`, so the generator and token parity are untouched.
- [x] A Playground check measures the contrast in both themes and fails on v0.5.24.

## Human test plan

On a white card (and on the page background), light and dark theme: an OFF switch is clearly visible and reads as OFF;
toggling it shows the change; a disabled OFF switch looks disabled, not just OFF.

## Done (2026-12-12), signed off by the user

Previewed three options (outline, solid grey, mid grey) in light and dark; the user chose **A**: OFF is a 1.5px outline
and a smaller thumb in the muted text colour, ON unchanged. The outline is 5.05:1 on a light card and 6.46:1 on a dark
one, the OFF thumb 4.6:1 on its track. The user then saw the thumb off in the first build: the track is rem-sized and
the thumb was in pixels, so under the Playground's 14px root the ON thumb sat on the right edge (gap 0) and the OFF
thumb low. The thumb is now rem-sized, centred vertically and placed from the edge it rests against.

Playground `switch-contrast-check`: 11/11 on the change, 6/9 of its first nine on v0.5.24; it also checks the thumb's
gaps (would have failed on the first build). Device, focus-ring, a11y-name, keyboard checks and the harness pass.
Birko.Web merge `b60552e`, tag `v0.5.25`; Playground `0c22257`. The unchecked b-checkbox's faint border (about 1.2:1)
is noted above and not changed.

