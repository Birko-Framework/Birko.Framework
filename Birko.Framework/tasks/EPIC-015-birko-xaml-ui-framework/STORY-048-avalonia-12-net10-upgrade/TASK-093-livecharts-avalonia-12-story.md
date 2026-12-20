---
id: TASK-093
parent: STORY-048
feature: FEATURE-015
status: done
priority: P2
assignee: human
created: 2026-07-29
depends-on: []
blocks: [TASK-092]
pr: null
github-issue: null
jira-key: null
---

# Decide the LiveCharts story for Avalonia 12 (the only blocker on the bump)

## Context

**This is the one thing standing between us and Avalonia 12** — not the API surface, which turned out
to be two small code fixes (TASK-092). Verified on NuGet 2026-07-29:

| Version | Avalonia dep | SkiaSharp | TFMs | Status |
|---|---|---|---|---|
| `2.0.5` (**latest stable**) | `11.0.0` | 2.88 (via `LiveChartsCore.SkiaSharpView`) | `net6.0`, `net8.0`, `netstandard2.0` | incompatible with Av12 |
| `2.1.0-dev-798` | `12.0.0` | 3.x | `net8.0`, `net10.0` | works — spike-tested |

Avalonia 12 requires **SkiaSharp 3.119.4** and Avalonia majors are **not binary compatible**, so
LiveCharts 2.0.5 cannot be used against Avalonia 12 on either axis. There is no stable 2.1.0 — the
only published 2.1.0 builds are `-dev-*` prereleases (`-247`, `-292`, `-365`, `-570`, `-798`).

In the spike, `2.1.0-dev-798` restored cleanly, `BChart.cs` compiled unchanged, and `ChartTests`
passed. So the technical path works — the question is whether `Birko.Xaml.Avalonia`, a framework
library that consumer solutions depend on, should carry a `-dev` prerelease into their dependency
graphs. That's a judgment call for a human, hence `assignee: human`.

`BChart` came from EPIC-015 STORY-035 (Tier-2 composites, "chart on LiveCharts2") and is currently a
hard `PackageReference` in `Birko.Xaml.Avalonia.csproj:20` — every consumer of the whole XAML library
pulls LiveCharts + SkiaSharp whether they chart or not.

### The three options

1. **Ship on `2.1.0-dev-798`.** Fastest; unblocks TASK-092 immediately. Cost: a prerelease in a
   framework library, pinned exactly (never floating), with a follow-up to move to stable.
2. **Wait for a stable 2.1.0.** Zero risk, unknown date — parks the whole `net10.0` move behind a
   third party's release schedule.
3. **Decouple `BChart` behind an interface** so charts can lag the toolkit — e.g. move the LiveCharts
   dependency into a `Birko.Xaml.Avalonia.Charts` sibling, leaving the core library chart-free. Most
   work, but it also fixes the standing "everyone pays for SkiaSharp" problem and matches the
   framework's own optional-sibling pattern (`Birko.Models.*.SQL`, the per-backend store projects).

Option 3 is the one that stops this recurring at Avalonia 13 — recommend it if the extra scope is
acceptable, otherwise option 1 with a tracked follow-up.

## Acceptance criteria

- [x] Check whether a stable `LiveChartsCore.SkiaSharpView.Avalonia 2.1.0` has shipped since 2026-07-29 (re-query NuGet — this may have resolved itself).
- [x] One of the three options chosen, with the reasoning recorded here (not just in a commit message). A fourth
      option turned up and was taken: the stable **2.2.0**. See *Outcome*.
- [x] If option 1: not taken (no prerelease).
- [x] If option 3: not taken. See *Outcome* for what stays open.
- [x] `ChartTests` green under whichever path is chosen (measured in the scratch copy; the real bump is TASK-092).
- [x] TASK-092 unblocked with a concrete version to pin: `2.2.0`.

## Outcome (2026-12-20)

**The blocker resolved itself: use the stable `LiveChartsCore.SkiaSharpView.Avalonia 2.2.0`.** The user asked to
check the current versions before choosing, and that check settled it. No prerelease is needed, and the decision
the three options above framed no longer arises.

- **NuGet, 2026-12-20.** There is still no stable 2.1.0. **2.2.0 shipped on 2026-11-19.** Its release notes call it
  *"the first stable release that runs on Avalonia 12"*: one package for 11 and 12, built against Avalonia 11.0.0.
  Its nuspec still names Avalonia 11.0.0 and SkiaSharp 2.88.9 as minimums, so the notes were measured, not taken on
  trust (below).
- **Measured.** I made a scratch copy of `Birko.Xaml.{Core,Avalonia,Shell}` and `Birko.Xaml.Avalonia.Tests`, bumped it
  to Avalonia 12.2.2, `net10.0`, xunit v3 and LiveCharts 2.2.0, built it, and ran the suite:
  - **448/448 green**, the three `ChartTests` included;
  - NuGet resolves **SkiaSharp 3.119.4**, Avalonia 12's version, so LiveCharts' 2.88 floor does not hold the engine
    back;
  - the headless `chart.png` draws both series with points, gridlines and axis labels.
  The code changes the bump needs are recorded in TASK-092.
- **What stays open from option 3.** Every consumer of `Birko.Xaml.Avalonia` still pulls in LiveCharts, whether or not
  it draws a chart. That is now a size and dependency question only: it no longer blocks anything. It is not filed. If
  someone needs a chart-free XAML library, splitting the chart out is the design to use.
- **The human check moves to TASK-092.** The test plan below needs the bumped gallery, which only exists after
  TASK-092, so it is carried there and not ticked here.

## Out of scope

- The bump itself (TASK-092).
- Replacing LiveCharts with a different charting library — a much bigger call; only raise it if 2.1.0 turns out to be abandoned.

## Human test plan

- [ ] (moved to TASK-092, which produces the bumped gallery) Render the gallery's chart demo (both series) and confirm axes, legend, colors and animation still look right — SkiaSharp 2.88→3 is a rendering-engine major, and `ChartTests` only asserts `Series.Count() == 2`.

## Implementation plan

_Populated by `/tasks plan TASK-093` — leave empty until then._
