---
id: TASK-095
parent: STORY-048
feature: FEATURE-015
status: done
priority: P2
assignee: ai
created: 2026-07-29
depends-on: []
blocks: [TASK-092]
pr: null
github-issue: null
jira-key: null
---

# Screenshot baseline gate for the Avalonia suite (build it *before* the Av12 bump)

## Context

**The Avalonia suite is visually blind.** Verified 2026-07-29 by grepping the whole test project for
`baseline|golden|snapshot|ComparePixels|GetPixel|expected.png` — **zero hits**. 18 tests call
`CaptureRenderedFrame(window)` and then `frame?.Save(...)` to a directory, and assert only structural
facts alongside it. `ChartTests.cs:88` is representative:

```csharp
var frame = HeadlessWindowExtensions.CaptureRenderedFrame(window);
frame?.Save(Path.Combine(dir, "chart.png"));
Inner(chart).Series!.Count().Should().Be(2);   // <- the only assertion
```

So **144/144 green does not mean visually unchanged.** That is tolerable on a stable toolkit and
actively dangerous for TASK-092, which changes the rendering engine underneath (SkiaSharp 2.88 → 3)
*and* the base control themes (Fluent 12 restyled its own). A visual regression would ship green.

This is the **same class of gap** as the CSS drift found on 2026-07-29: generated CSS had been
hand-edited and `CssParityTests` had been red on main, while the AXAML dictionaries had only a
`verify` CLI verb and nothing ran a CLI verb by itself. That was closed with `AxamlParityTests`
gating from the *suite*. Same fix shape here: the artifact must be compared by something that runs
on every build.

**Sequencing matters and is the point of this task.** The baseline must be captured on **Avalonia
11.2.3**, so the bump has a real before-picture to be diffed against. Build it after the bump and it
just enshrines whatever 12 happens to render, which is worth nothing.

### Design notes

- Headless Skia is already enabled — `TestApp.BuildAvaloniaApp()` uses
  `AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }`, so real pixels are available.
  No infrastructure change needed.
- Compare with a **tolerance** (per-pixel delta + a max-differing-pixel-fraction), not byte equality
  — antialiasing and font rasterization vary across machines and SkiaSharp patches. A strict
  byte-compare will flap in CI and get disabled, which is worse than no gate.
- Commit baselines as test assets; on failure write the actual + a diff image next to the expected so
  the reviewer can see *what* moved without re-running locally.
- Re-baselining must be a deliberate, reviewable act (an explicit switch/env var), never automatic.
- The 32 Avalonia test classes were all made to pass in isolation on 2026-07-29 — don't regress that:
  the gate must not depend on another test having rendered first.

## Acceptance criteria

- [x] A shared comparison helper (capture → compare against a committed baseline → on mismatch write actual + diff) usable from the existing screenshot tests.
- [x] Tolerance-based comparison with the threshold chosen deliberately and commented; verified to actually **fail** by perturbing one baseline (the same way `AxamlParityTests` was proven).
- [x] Baselines captured on **Avalonia 11.2.3** (in fact 11.3.23, what `11.*` builds today) and committed, covering at minimum: chart, form field types, ribbon, shell, mobile shell, modal, drawer, kanban, command palette, object tree, XML viewer, markdown editor, tree.
- [x] An explicit re-baseline path (env var or flag) that is not the default and is documented.
- [x] Every gated test still passes **in isolation** (no ambient-`Application` or render-order dependency).
- [x] Baseline set is complete-by-construction — a test that captures a frame but has no baseline fails rather than silently skipping (the `Themes/`-holds-exactly-the-generated-set trick from `AxamlParityTests`).
- [x] `Recent Updates` entry; the gap and its fix recorded in `Birko.Xaml.Avalonia.Tests/CLAUDE.md`.

## Outcome (2026-12-20)

The Avalonia suite now compares what it renders. **All 37 screenshot captures** pass their frame to
`ScreenshotBaseline.Check(frame, name)`. The baselines are 68 PNGs (622 KB) in
`tests/Birko.Xaml.Avalonia.Tests/Baselines/`, captured on **Avalonia 11.3.23**: the project floats on `11.*`, so that is
what builds today, not the 11.2.3 named above. On a mismatch the test fails and writes `<name>.actual.png` and
`<name>.diff.png` (differing pixels red over a faded baseline) next to the baseline; both are git-ignored.

- **Tolerance.** A pixel differs when a channel moves by more than 24, and a frame fails when more than 0.1% of its
  pixels differ. The reasoning is commented on both constants.
- **Proven to fail, twice:**
  - `ScreenshotBaselineTests` fails on a recoloured 100×20 patch and on a 1-pixel size change, and passes an
    identical frame and tolerance-sized noise;
  - a real token change: the light theme's `BColorPrimary` set to red failed **24** screenshot tests (192 to 7,362
    pixels each: shell, forms, modals, ribbon, tree, sliders), and the diff images show the changed parts in red.
    With the token restored, the suite was 453/453 again (454 with the drawer test added after).
- **Re-baselining** happens only with `BIRKO_REBASELINE=1`. It is refused off Windows, because Linux renders would
  replace the baselines, pass there and fail on every Windows run.
- **Complete by construction.** `ScreenshotBaseline.Names` must equal the folder's files (`The_baseline_folder_holds_exactly_the_listed_names`),
  a frame with an unlisted name fails, and a listed name with no file fails.
- **Isolation.** Every screenshot class passes run on its own, and 12 consecutive full runs passed after the fixes
  below.
- **Windows only, recorded as a limitation.** The comparison is skipped off Windows, and CI runs on Linux, so the gate
  bites in Windows runs. That is where TASK-092 is checked. The test app embeds no font, so a different Windows
  version (Segoe UI Emoji differs between 10 and 11) can fail frames with no Birko change. Then re-baseline on that
  machine and say so in the commit. Embedding fixed fonts would remove this, but it changes every frame, and it was
  not done here.

**The gate found two frames that depended on timing, on its first runs:**

- **`chart.png`** was caught mid-animation (the series part-way up), or before LiveCharts' first draw. That draw comes
  ~0.1–0.25 s after layout, measured in full runs. The test now switches the animation off before the window shows,
  and takes frames until two in a row match and are not blank. While building this, a blank-frame check of mine read
  `SKBitmap.Pixels` per pixel, which copies the whole array each time. That quadratic loop is what made blank frames
  take minutes and look like a stuck renderer; it was fixed, and the "stuck" theory was dropped.
- **`command-palette.png`** sometimes showed the search box unfocused although it had focus (probed: `IsFocused` true
  in both outcomes). Two more render ticks before the capture fixed it. `window.Activate()` was tried first; it changed
  nothing and was removed.
- **A drawer screenshot was added** (`DrawerTests.Capture_drawer_screenshot`): the criterion lists the drawer, and
  until now it was checked only structurally.
- **`task822-light.png`** was captured straight after `Show()`. It now lays out and runs posted work first (a review
  finding; it had not failed yet).

Review: one `/code-review medium` pass with four findings. Three were fixed: rebaseline refused off Windows, task822
settles, the chart animation off before `Show()`. One was recorded: the font limitation above. Removed on the way:
`BIRKO_TASK822_PNG_DIR`, which only `Task822ThemeTests` read; its frame now goes to `BIRKO_SHOTS` like the rest.

The human test plan below is not run. The token restyle above was done by me as the failure proof, so it does not
replace a person judging whether the message and diff are clear.

## Out of scope

- The Avalonia 12 bump (TASK-092) — this task only builds the net.
- Cross-platform baselines (Linux/macOS renderers differ); Windows-only is fine, note the limitation.
- Web-side visual regression (`Birko.Web.*` verifies via the Playground) — different toolchain.

## Human test plan

- [x] (passed 2026-12-22, by the user: the diff and the message make the change clear) Deliberately restyle one token (e.g. a primary brush), run the suite, and confirm the failure message + diff image make the change obvious to someone who didn't write the test.
- [x] (passed 2026-12-22, by the user) Confirm the baselines are legible as reviewable artifacts in a PR diff (image-sized, sensibly named), not an opaque blob dump.

## Implementation plan

_Populated by `/tasks plan TASK-095` — leave empty until then._
