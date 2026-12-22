---
id: TASK-1114
parent: EPIC-001
feature: FEATURE-015
status: todo
priority: P2
assignee: ai
created: 2026-12-22
depends-on: [TASK-672]
blocks: []
pr: null
github-issue: null
jira-key: null
---

# b-level-meter: the segmented level meter on the web, with adjustable zones

## Context

The user's decision 2026-12-22 (FEATURE-015 D18): the level meter BardStudio asked the framework for becomes a shared
control on both platforms, with adjustable zones. The desktop half is `BLevelMeter` (TASK-672); this is the web half,
in `Birko.Web.Components`, with the same model so the two read alike.

## Acceptance criteria

- [ ] `b-level-meter`: `level` and `peak` attributes in [0..1] (clamped; peak 0 = none), `segments`, `orientation`
      (vertical default), token-driven.
- [ ] Zones: any number, each a start position (0–1) and a colour (a `--b-*` token or any CSS colour); default green /
      yellow / red at 0 / 0.6 / 0.85 from the success / warning / danger tokens. Settable from markup and from script.
- [ ] Peak colour and unlit brightness adjustable (CSS custom properties).
- [ ] Read as a read-only level by assistive tech (`role="meter"` with `aria-valuenow` / min / max), not as decoration.
- [ ] Playground demo (animated, a quota, a reversed "bad when low" example) and a check: zone mapping, lit count, peak,
      clamping, the ARIA values; red before the component exists.
- [ ] Components README; ships in the next Birko.Web tag. Birko.Web work in a worktree.

## Human test plan

- [ ] In the Playground, the animated meter and the examples read in every theme; a screen reader announces the level.

## Implementation plan

_Populated by `/tasks plan TASK-1114` — leave empty until then._
