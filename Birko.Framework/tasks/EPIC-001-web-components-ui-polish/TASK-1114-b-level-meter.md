---
id: TASK-1114
parent: EPIC-001
feature: FEATURE-015
status: done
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

- [x] `b-level-meter`: `level` and `peak` attributes in [0..1] (clamped; peak 0 = none), `segments`, `orientation`
      (vertical default), token-driven.
- [x] Zones: any number, each a start position (0–1) and a colour (a `--b-*` token or any CSS colour); default green /
      yellow / red at 0 / 0.6 / 0.85 from the success / warning / danger tokens. Settable from markup and from script.
- [x] Peak colour and unlit brightness adjustable (CSS custom properties).
- [x] Read as a read-only level by assistive tech (`role="meter"` with `aria-valuenow` / min / max), not as decoration.
- [x] Playground demo (animated, a quota, a reversed "bad when low" example) and a check: zone mapping, lit count, peak,
      clamping, the ARIA values; red before the component exists.
- [x] Components README; ships in the next Birko.Web tag. Birko.Web work in a worktree.

## Human test plan

- [x] (passed 2026-12-22, by the user) In the Playground, the animated meter and the examples read in every theme; a screen reader announces the level.

## Implementation plan

Not drafted separately: D18 and the desktop's TASK-672 set the model; the criteria name the rest.

## Outcome (2026-12-22)

`Birko.Web.Components/src/feedback/b-level-meter.ts` (`BLevelMeter`, exported with `LevelZone`), the same model as the
desktop's `BLevelMeter`: `level` / `peak` clamped to 0–1 (not a number reads 0; peak 0 = no line), `segments` (at least 1),
`orientation` (vertical default, bottom-up; horizontal left-to-right), `label`. Zones: the `zones` attribute
(`start:colour, …`, commas inside a colour's parentheses kept) or `setZones([...])`, any number and order; a segment takes
the zone with the highest start its lower edge has reached, one below every start the lowest zone; default green / yellow /
red at 0 / 0.6 / 0.85 from `--b-color-success / -warning / -danger`. A zone colour must be a plain CSS colour or `var(...)`,
checked against a character set, since it lands in a style attribute: anything else is dropped. `setLevel(level, peak?)`
for meters updated many times a second. Custom properties: `--b-level-meter-peak`, `-unlit-opacity`, `-track`, `-gap`,
`-thickness`, `-length`. Assistive tech: `role="meter"`, `aria-valuenow` 0–100, `aria-orientation`, named by `label`
(default `bwc.levelMeter.label`, in en / cs / sk). No events: nothing on it is interactive.

**Checks:** Playground `level-meter-check` **26/26** (on Birko.Web main it fails: the component does not exist): lit count
and clamping, the peak edge (vertical and horizontal), default zones against the resolved tokens, reversed zones in any
order, a list starting above 0, `setZones`, an unsafe colour dropped, the meter role and values, the i18n label. Also
TypeScript 5.6.3 strict (as CI), `verify` 0 failing, `entry-points-check` 433/433, `locale-keys-check` 26/26,
`keyboard-check` 266/266, `a11y-name-check` 43. The Playground shows it: a plain entry and a live demo (audio-like meters
with a held peak, a quota, a reversed battery).

**Code review (medium), two findings, both fixed and each caught by a check that fails on the old code:**
`setLevel(level, peak)` set two attributes and rendered twice (measured: 3 renders per call with the observer), now it
batches them into one render, and the zones are parsed once per render instead of once per segment; the colour filter
allowed any CSS function through its character set, so `0:url(logout)` made the browser fetch a URL, now only colour
syntax passes (hex, named, `rgb / rgba / hsl / hsla / hwb / lab / lch / oklab / oklch / color / color-mix`, and `var()`
naming a custom property).

**Parity:** `PARITY.md` row `b-level-meter | built | BLevelMeter`; `ParityListTests` 34/34 with `BIRKO_REQUIRE_LIVE`.

**Branches:** Birko.Web `task/TASK-1114` and Framework `task/TASK-1114` (the parity row, this file), held together because
the parity test and CI read Birko.Web main; the Playground's demo and check are committed with the merge. Ships with
TASK-1099 and TASK-1113 in Birko.Web v0.5.27.
