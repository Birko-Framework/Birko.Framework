---
id: TASK-672
parent: EPIC-015
feature: FEATURE-015
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
priority: P2
assignee: ai
created: 2026-10-19
depends-on: []
blocks: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# BLevelMeter: BardStudio's level meter in Birko.Xaml.Avalonia, with adjustable zones

> **Narrowed 2026-12-22 by the user's decision (FEATURE-015 D18):** only the level meter moves into the framework, with
> adjustable zones (any number, each a start position and a colour). The knob and both fader styles stay in BardStudio.
> The web counterpart is [[TASK-1114]]. The original request follows for the record; the acceptance criteria below are
> the narrowed ones.

> **Filed 2026-10-19 from BardStudio.** BardStudio asked for this on 2026-07-14 in
> `C:\Source\Birko\Consumers\BardStudio\docs\framework-backports-prompt.md` Part 2. Its Part 1 bug fixes landed
> that day; Part 2 was never filed here, so the framework's pick never saw it. BardStudio TASK-005 ("Adopt promoted
> Birko.Xaml controls") is the consumer-side half and is blocked on this task.

## Context

Checked 2026-10-19: `Birko.Xaml.Avalonia` has no `BKnob`, no `BLevelMeter` and no fader slider themes. BardStudio
carries them locally in `src\BardStudio.UI\`:

| Local source | Promote as |
|--------------|------------|
| `Controls\KnobControl.axaml(.cs)` | `BKnob` |
| `Controls\VuMeterControl.axaml(.cs)` | `BLevelMeter` |
| `Styles\DjHardware.axaml` fader ControlThemes | `BSliderFader`, `BSliderCrossfader` in `Controls\Inputs.axaml` |

Copy and adapt; never reference the consumer. BardStudio stays untouched here; switching it over is its TASK-005.

## The request, per control

Rules for all three: token-driven (`{DynamicResource B*}`, no hard-coded hex), registered in the right category
file per `Birko.Xaml.Avalonia/CLAUDE.md`, and a Gallery section that shows each across the theme variants. Keep the
web `b-*` naming parity where it makes sense.

- **`BKnob`**: rotary value input with a 270° sweep starting at 7 o'clock.
  - Styled properties `Value` (TwoWay), `Minimum`, `Maximum`, `DefaultValue`.
  - Vertical drag adjusts the value. The mouse wheel takes fine steps (range / 40).
  - Double-click resets to `DefaultValue`. Detect it with `ClickCount == 2` in `PointerPressed`, not the
    `DoubleTapped` event: a handled `PointerPressed` suppresses that event.
  - `PointerCaptureLost` clears the drag flag. Constant brushes and pens are cached as static fields.
  - Replace the local `AccentColor` with token brushes (default `BColorPrimaryBrush`), keeping an override.
  - Consider an `IsCentered` look for symmetric ranges.
  - A plain `Control` subclass, with no UserControl/axaml pair.
- **`BLevelMeter`**: a segmented LED level meter with peak hold.
  - `Level` and `PeakLevel` in [0..1], plus `SegmentCount`.
  - Its green, yellow and red zones map to the `BColorSuccess`, `BColorWarning` and `BColorDanger` tokens.
  - Orientation, if it is cheap.
  - Also useful for telemetry and dashboards, not only audio.
- **`BSliderFader` / `BSliderCrossfader`**: named ControlThemes.
  - The fader is a vertical slot with a rectangular cap, a grip line and no fill. The crossfader is the horizontal
    form with a centre detent mark.
  - Build on the existing `BSliderRepeat` / `BSliderThumb` scaffolding in `Inputs.axaml` instead of duplicating it.
    Tokenize the slot and cap colours.
  - Where feasible, use one thumb theme parameterized by orientation. BardStudio has two near-identical copies.

## Acceptance criteria

- [x] `BLevelMeter` in `Birko.Xaml.Avalonia`: `Level` and `PeakLevel` in [0..1] (clamped; peak 0 = none), `SegmentCount`,
      `Orientation`, token-driven, no hard-coded colours.
- [x] **Zones** (D18): `Zones`, any number of `LevelZone { Start, Brush }`; a segment takes the zone whose start it has
      reached; with none set, green / yellow / red at 0 / 0.6 / 0.85 from `BColorSuccess` / `BColorWarning` / `BColorDanger`
      (following the theme). A zone's brush may be a `DynamicResource`.
- [x] Adjustable: `PeakBrush` (BardStudio's per-deck colours), `UnlitOpacity`.
- [x] Assistive tech reads it as a read-only level (a range value), not as nothing.
- [x] Tests: zone mapping (default, custom, reversed), lit count, peak position, clamping, re-render when a zone changes;
      a screenshot baseline.
- [x] The Gallery shows it animated, plus a quota and a reversed ("bad when low") example, in every theme.
- [x] Project `CLAUDE.md` / README, `docs/xaml.md` list it. (`PARITY.md` is keyed by web components and rejects a row for one the web lacks: the row lands with `b-level-meter`, [[TASK-1114]].)
- [x] BardStudio TASK-005 is told: the meter landed; the knob and faders stay local (D18).

## Out of scope

- `TurntableControl` and `WaveformControl`. They stay app-specific.
- `BKnob`, `BSliderFader`, `BSliderCrossfader`: not promoted (D18).
- Changing BardStudio. The adoption is its TASK-005, and it may keep its hard-coded fader colours on purpose.

## Human test plan

- [x] (passed 2026-12-22, by the user, with a theme switch) In the Gallery, watch the animated meter and the quota / reversed examples in every theme: the zones read, the peak
      line holds, the unlit segments are visible but quiet.

## Implementation plan

Not drafted separately: D18 and the criteria above were the plan.

## Outcome (2026-12-22)

`Controls/BLevelMeter.cs`: a drawn `Control` (no template), written against the Birko tokens rather than copied from
BardStudio's `VuMeterControl` (fixed hex colours, a fixed 16 segments, an `IsDeckB` flag). `Level` / `PeakLevel` clamp to
[0..1] (NaN reads 0; peak 0 = no line); `SegmentCount` (at least 1); `Orientation` (vertical fills bottom-up, horizontal
left-to-right); `PeakBrush` (BardStudio's per-deck cyan / magenta), `TrackBrush`, `UnlitOpacity` (an unlit segment is its
zone colour faded).

**Zones (D18):** `Zones` is a list of `LevelZone { Start, Brush }`, any number, any order. A segment takes the zone with the
highest start its lower edge has reached; a segment below every start takes the lowest zone, so a list starting above 0
still colours the bottom. `LevelZone` is an `AvaloniaObject`, so a brush can be a `DynamicResource` (proved in the Gallery's
XAML, which resolves the dark theme's colours). With none set: green / yellow / red at 0 / 0.6 / 0.85 from
`BColorSuccess` / `BColorWarning` / `BColorDanger`, re-resolved on a theme switch. A zone's change redraws.

**Accessibility:** a read-only range value (0–100) with the progress-bar role, raising value changes, as the web's
`role="meter"` will.

**Tests** (`BLevelMeterTests`, 20): lit count across levels and clamping (incl. NaN, below 0, above 1); the peak segment;
a segment count below one; default zones per theme (Light, Dark); custom zones in any order, reversed ("bad when low");
a list starting above 0; a zone brush change redraws (counted on pixels: red segments become blue); the automation range;
`level-meter.png` (three vertical meters with peaks, a 91% quota, a reversed 12% battery; looked at).

**Gallery:** a "Level meter" card in Controls: three live meters animated like audio with a held, falling peak; a quota;
a reversed battery with its zones declared in XAML. Rendered headless in dark: the zones resolve.


**Code review (medium):** two findings on the meter, both fixed with a test that fails without the fix:
a reached zone with no brush (unset, or a resource not resolved yet) took the lowest zone's colour, now its segments are
left undrawn (`A_reached_zone_without_a_brush_leaves_its_segments_undrawn`); `Zones.Clear()` raised a Reset with no old
items, so cleared zones stayed subscribed and kept the meter alive, now `ResetBehavior.Remove`
(`A_cleared_zone_no_longer_holds_its_meter`, a weak reference). A third finding was on TASK-103's focus helper and is
fixed in its own commit. 508/508.

Not promoted (D18): BardStudio's knob and fader styles. BardStudio's TASK-005 is told.
