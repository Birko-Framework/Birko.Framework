---
id: TASK-096
parent: STORY-048
feature: FEATURE-015
status: done
priority: P2
assignee: ai
created: 2026-07-29
depends-on: [TASK-092]
blocks: []
pr: null
github-issue: null
jira-key: null
---

# Roll Avalonia 12 out to consumer repos in lockstep

## Context

**Avalonia majors are not binary compatible** — the upstream release notes are explicit that all
third-party libraries must be recompiled against the new version. So the moment TASK-092 ships
`Birko.Xaml.Avalonia` built against Avalonia 12.1.0, any consumer still on 11.2.3 breaks — and
because `Birko.Xaml.*` are referenced as **real assemblies** (the EPIC-015 convention break: real
`.csproj` class libraries, not `.shproj`/`.projitems` source includes), a mismatch surfaces as a
load/bind failure at runtime rather than a compile error at build time. That's the bad direction to
find out.

Consumers live in their own repos (`Birko/Consumers/…`), outside this aggregator, so they can't be
fixed in the same commit as TASK-092 — hence this task, and hence the ordering: land TASK-092, then
sweep consumers immediately, not eventually.

The gallery app is also a consumer: EPIC-015's completion note records "the gallery lives in
Consumers/", and `Birko.Xaml.Avalonia.Tests` references `Birko.Xaml.Shell` specifically so the
parity-screenshot test can render the real `GalleryView`.

### What each consumer needs

- `TargetFramework` → `net10.0` (Avalonia 12 dropped `net6.0`/`netstandard2.0`; `net8.0` still works
  but defeats the point).
- Its own direct `Avalonia*` `PackageReference`s → 12.1.x, including `Avalonia.Desktop`,
  `Avalonia.Fonts.Inter`, `Avalonia.Diagnostics` and any platform backends the framework projects
  don't reference.
- **`Avalonia.Diagnostics` is removed in 12** → replace with `AvaloniaUI.DiagnosticsSupport` and
  `AttachDevTools()` → `AttachDeveloperTools()`. This hits app-startup code, which is consumer-side
  only, so TASK-092's build never sees it.
- `AppBuilder` review: `.UseSkia()` now wants an explicit `.UseHarfBuzz()` + the `Avalonia.HarfBuzz`
  package for text shaping (per the 12 docs; headless rendered fine without it, a windowed app is the
  real test — same open question as TASK-092's human test plan).
- Any consumer-side use of the APIs that broke here: drag-drop (`DataObject`/`DoDragDrop`/
  `e.Data`), `GotFocus`/`LostFocus` handlers typed as `GotFocusEventArgs`, `Gestures.*` events in
  XAML (the prefix is dropped — the events moved to `InputElement`), `Window.SystemDecorations` /
  `ExtendClientAreaChromeHints`, `OpenFileDialog`/`SaveFileDialog`, `IStyleable`.
- Consumer test projects using `Avalonia.Headless.XUnit` need the same xunit v2 → v3 swap as
  TASK-092, **including keeping `xunit.runner.visualstudio`** or `dotnet test` silently finds no tests.

## Acceptance criteria

- [x] Every repo referencing `Birko.Xaml.Avalonia` / `Birko.Xaml.Shell` enumerated (search `Birko/Consumers/`; don't rely on memory of which ones exist).
- [x] Each one on `net10.0` + Avalonia 12 (`12.*`, resolving 12.2.2), building clean.
- [x] (none to do: no consumer attaches DevTools) `Avalonia.Diagnostics` → `AvaloniaUI.DiagnosticsSupport` with `AttachDeveloperTools()` wherever DevTools was attached.
- [x] Each consumer's own suite green; any consumer headless-xunit project migrated to v3 with `dotnet test` still discovering tests.
- [x] The gallery app launches and its demos render (it is the de-facto visual smoke test for the whole catalogue).
- [x] No repo left referencing Birko.Xaml at Avalonia 11 — including any that only reference it transitively through an aggregator project.

## Out of scope

- The framework-side bump (TASK-092) and its warning sweep (TASK-094).
- Non-Avalonia consumers of unrelated `Birko.*` projects — they are unaffected by this and must not be dragged into the change.
- Migrating consumers to `net10.0` for reasons other than Avalonia.

## Human test plan

- [x] Launch each consumer app and click through its main flows — a binary-compatibility mismatch shows up as a runtime load failure, which no build step catches.
  - [x] Birko.Xaml.Gallery — passed 2026-12-22, by the user: Kanban drag, all four themes, the chart (TASK-092's checks).
  - [x] BardStudio — passed 2026-12-22, by the user: every screen opened, no crash; text and placeholders render.
  - [x] Latent — passed 2026-12-22, by the user: the window, both folder placeholders and both folder pickers work.
- [x] N/A: no consumer attaches DevTools (see Outcome). Open DevTools in a consumer app after the `AttachDeveloperTools()` swap and confirm the inspector still attaches.
- [x] Check text rendering and font fallback in a real window (the `.UseHarfBuzz()` question). Passed 2026-12-22, by the user: text renders correctly in BardStudio's window on Avalonia 12 without `.UseHarfBuzz()`, so the package is not needed.

## Implementation plan

Not drafted: the Context's per-consumer list was the plan.

## Outcome (2026-12-22)

`Birko/Consumers` searched for `Birko.Xaml` and `Avalonia`: three consumers, no others (Symbio does not reference
Birko.Xaml). Each was moved the day TASK-092 landed (36b260e5):

| Consumer | Commit | Change | Checked |
|---|---|---|---|
| Birko.Xaml.Gallery | 905aa31 | `net8.0` to `net10.0`; Avalonia packages `11.*` to `12.*` | builds; `--screenshots` renders all 13 section/theme PNGs (looked at: Kanban, ribbon, dark controls); window starts |
| BardStudio | b452dea | central versions `11.*` to `12.*` (DataGrid resolves 12.1.2) | solution builds; suite 2/2; BardStudio.UI window starts |
| Latent | ec212c9 | central versions `11.*` to `12.*`; Tmds.DBus.Protocol pin removed | solution builds; suites 11/11 and 21/21; Latent.Ui window starts |

**Consumers float on `12.*`, not an exact pin**, as Latent's last commit argued for: a framework bump within 12.x then
cannot become a downgrade error. The framework itself pins exactly (12.2.2), because the screenshot baselines need a
fixed renderer.

**Latent's `Tmds.DBus.Protocol` pin** (0.21.3, for GHSA-xrw6-gwf8-vvr9) was removed under the condition its own comment
set: Avalonia.FreeDesktop 12.2.2 requires >= 0.94.1, so the pin had become a downgrade (NU1109); the resolved version is
0.94.1. A note in `Directory.Packages.props` records it.

Not needed: no consumer used `Avalonia.Diagnostics` / `AttachDevTools`, the removed drag-drop or focus APIs, `Gestures.*`,
the file dialogs or `IStyleable`, and none has an `Avalonia.Headless.XUnit` test project (their xunit v2 suites have no
Avalonia). `Watermark` in consumer views (Gallery 2, BardStudio 6, Latent 2) is an obsolete warning only.

**Seen, not caused here:** BardStudio logs `SQLite Error 1: 'no such column: __BackgroundJobs.Guid'` at startup: its
local database predates a background-jobs column. Unrelated to Avalonia; reported to the user.

Parked at verify: the human test plan (click through each app, text rendering in a real window) needs a person. The
DevTools item does not apply.
