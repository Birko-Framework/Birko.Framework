---
id: TASK-092
parent: STORY-048
feature: FEATURE-015
status: done
priority: P2
assignee: ai
created: 2026-07-29
depends-on: [TASK-093, TASK-095]
blocks: [TASK-094, TASK-096]
pr: null
github-issue: null
jira-key: null
---

# Bump Birko.Xaml to Avalonia 12 / `net10.0` + xunit v3 (Kanban DataTransfer, focus event)

## Context

The whole migration, **verified end-to-end in a scratchpad on 2026-07-29** — four repos copied,
bumped, built, suite run: **144/144 green** in 6.5s. This task is applying that exact recipe to the
real repos. Do not re-derive it; the diffs below are what actually compiled and passed.

Blocked on **TASK-093** (LiveCharts has no stable Avalonia-12 release — that decision determines
which `LiveChartsCore.SkiaSharpView.Avalonia` version this task pins) and on **TASK-095** (the
screenshot baseline must exist *before* the bump, or the rendering shift lands unobserved).

Four repos move together (polyrepo — each is its own git repo):
`Framework/Birko.Xaml.Core`, `Framework/Birko.Xaml.Avalonia`, `Framework/Birko.Xaml.Shell`,
`Framework.Tests/Birko.Xaml.Avalonia.Tests`.

### 1. Project files

All four: `<TargetFramework>net8.0</TargetFramework>` → `net10.0`.

`Birko.Xaml.Avalonia.csproj` — `Avalonia`, `Avalonia.Themes.Fluent`, `Avalonia.Controls.DataGrid`
`11.2.3` → `12.1.0`; LiveCharts per TASK-093.
`Birko.Xaml.Shell.csproj` — `Avalonia` `11.2.3` → `12.1.0`.
`Birko.Xaml.Core.csproj` — TFM only (Avalonia-free, EPIC constraint #1 — keep it that way).
`Birko.Xaml.Avalonia.Tests.csproj` — `Avalonia.Headless.XUnit`, `Avalonia.Skia`,
`Avalonia.Themes.Fluent` → `12.1.0`; `xunit 2.9.3` → `xunit.v3 3.2.2`; **keep
`xunit.runner.visualstudio 3.1.5`** (see gotcha below).

### 2. `Kanban.cs` — the only production code break (4 × CS0433/CS0619/CS0117/CS1061)

Avalonia 12 removed `DataObject`, `DragDrop.DoDragDrop`, `DragEventArgs.Data`. Verified replacement:

```csharp
// line 23 — was: private const string CardFormat = "birko-kanban-card";
private static readonly DataFormat<KanbanCard> CardFormat =
    DataFormat.CreateInProcessFormat<KanbanCard>("birko-kanban-card");

// lines 110-112
var data = new DataTransfer();
data.Add(DataTransferItem.Create(CardFormat, card));
await DragDrop.DoDragDropAsync(e, data, DragDropEffects.Move);

// line 119 (OnDrop)
if (e.DataTransfer?.TryGetValue(CardFormat) is not KanbanCard card || Columns is null) return;
```

Typed `DataFormat<T>` is a net win — the old `Get()` returned `object` and the cast was unchecked.

### 3. `FormFieldTypesTests.cs:123` — the only test break

`GotFocus`/`LostFocus` now carry `FocusChangedEventArgs`; a synthesized bare `RoutedEventArgs`
throws `InvalidCastException` inside `Interactive.InvokeAdapter`:

```csharp
box.RaiseEvent(new FocusChangedEventArgs(InputElement.LostFocusEvent));
```

The other 7 `RaiseEvent` sites in the suite are `Button.ClickEvent` / `KeyEventArgs` — unaffected.

### 4. xUnit v3 — package-only

`Avalonia.Headless.XUnit 12.1.0` depends on `xunit.v3.extensibility.core 3.2.2`, so v2 and v3 both
define `FactAttribute` (10 × CS0433). Swapping to `xunit.v3` needed **zero source changes**:
`[AvaloniaFact]`/`[AvaloniaTheory]`, `[InlineData]`, `TestApp.cs`'s
`[assembly: AvaloniaTestApplication]` and FluentAssertions 7.0.0 all carried over unchanged.

**Gotcha:** xunit v3 runs on Microsoft.Testing.Platform (the assembly becomes an exe). Drop
`xunit.runner.visualstudio` and `dotnet test` reports *"No test is available"* while the exe still
passes 144/144 — a silently green CI that runs nothing. Keeping `xunit.runner.visualstudio 3.1.5`
alongside `xunit.v3` restores normal `dotnet test` discovery (verified: 144 passed either way).

### What needs no work (checked, not assumed)

All 20 `Birko.Xaml.Avalonia` AXAML files and 8 Shell views compile clean, **including the six
generated theme dictionaries**, `ThemeDictionaries`, `BThemeId`, `AvaloniaThemeManager`,
`ThemeCompositionTests` and `ControlThemeTests`. `AvaloniaUseCompiledBindingsByDefault` was already
`true`, so 12's new default changes nothing. `TopLevel.GetTopLevel(…)` (`Form.cs:336`,
`MobileShellView.axaml.cs:23`) is already the 12-recommended form.

### Re-measured 2026-12-20 (supersedes the version numbers and counts above)

TASK-093 closed on the stable **LiveCharts 2.2.0**. The recipe above was re-run in a scratch copy against the
current versions: **Avalonia 12.2.2**, `net10.0`, `xunit.v3 3.2.2` (`xunit.runner.visualstudio 3.1.5` kept), LiveCharts
2.2.0. Result: **448/448 green** (the suite has grown since July's 144), and NuGet resolves SkiaSharp 3.119.4. Beyond
the two fixes above, the bump needs these:

- **`Avalonia.Controls.DataGrid` has no 12.2.x.** Its latest is **12.1.2**; pin that. ColorPicker, Fluent, Skia and
  Headless.XUnit all have 12.2.2.
- **`Ribbon.cs:770`.** `TopLevel.PlatformSettings` is no longer public. Use `this.GetPlatformSettings()`
  (`Avalonia.VisualTree.VisualExtensions`).
- **`RibbonIconCentring.cs:58`.** `GetVisualRoot()` is gone. Use `TopLevel.GetTopLevel(icon)?.RenderScaling`.
- **Tests:**
  - `using Xunit.Abstractions;` goes in `JsonDiffViewerSplitTests` and `ParityListTests`, because v3's
    `ITestOutputHelper` is in `Xunit`;
  - `(Window)x.GetVisualRoot()!` becomes `(Window)TopLevel.GetTopLevel(x)!` in `JsonDiffViewerSplitTests`,
    `JsonDiffViewerTests`, `TagInputTests` and `RibbonTests`;
  - `KeyboardNavigationHandler.GetNext` is internal now. A helper in `RibbonKeyboardTests` and `RibbonTests` calls
    `TopLevel.FocusManager.FindNextElement(direction, new FindNextElementOptions { FocusedElement = from })` instead,
    and the Tab-order tests pass with it.
- **Obsolete warnings (TASK-094):**
  - `Watermark` becomes `PlaceholderText` on `TextBox` and `AutoCompleteBox`: 9 sites in `Form`, `RibbonFields`,
    `TagInput` and `DialogService`;
  - `RibbonToggleCommand.IsPressed` now hides `Button.IsPressed` (CS0108).

The gallery's chart demo has to be checked by eye after the bump: the TASK-093 human check now lives here.

## Acceptance criteria

- [x] All four projects target `net10.0` and reference Avalonia 12.2.x (DataGrid 12.1.2); solution + `.code-workspace` registrations still resolve.
- [x] `Kanban.cs` uses `DataTransfer`/`DataTransferItem`/`DoDragDropAsync`/`e.DataTransfer` with a typed `DataFormat<KanbanCard>`; drag-a-card-between-columns still works (by hand: human test plan).
- [x] `FormFieldTypesTests` raises `FocusChangedEventArgs`; the number-clamp-on-commit test passes.
- [x] Test project on `xunit.v3 3.2.2` **with** `xunit.runner.visualstudio` retained — `dotnet test` discovers and runs the suite (not just the exe).
- [x] `Birko.Xaml.Avalonia.Tests` all green (454 now, TASK-095 added 6); `Birko.Xaml.Core.Tests` (121) and `Birko.DesignTokens.Tests` (67) still green.
- [x] `Birko.Xaml.Core` still has zero Avalonia references (EPIC-015 WPF-addendum constraint #1).
- [x] TASK-095's baseline gate passes, or every intentional pixel diff is reviewed and re-baselined with a note saying why.
- [x] `Recent Updates` entry in `CLAUDE.md` + each affected project's `CLAUDE.md`; `/verify-conventions` clean (the repo-local shadow, renamed from `verify-birko-conventions`).

## Out of scope

- The 28 obsolete warnings (`Watermark`, `Bitmap.Save`) — TASK-094. They do not block the build.
- Building the baseline gate — TASK-095.
- The LiveCharts version decision — TASK-093.
- Consumer repos — TASK-096.
- WPF (still deferred per EPIC-015).

## Human test plan

- [x] (passed 2026-12-22, by the user) Launch the gallery app and drag a Kanban card between two columns — it moves, and the drop lands in the target column (the rewritten drag-drop path is the one thing headless tests exercise least).
- [x] (passed 2026-12-22, by the user) Swap all four themes at runtime in the gallery — light/dark/neon/finstat each re-resolve; no missing-resource fallbacks or unstyled controls.
- [x] (passed 2026-12-22, by the user, in BardStudio's window: Avalonia 12 without `.UseHarfBuzz()` renders text correctly, so no HarfBuzz package is needed) Confirm text renders correctly in a real windowed app. `TestApp.BuildAvaloniaApp()` calls `.UseSkia()` **without** the `.UseHarfBuzz()` that the Avalonia 12 docs now say is required for text shaping; it rendered fine headless, but a windowed app is the honest check. If text is broken, add the `Avalonia.HarfBuzz` package + `.UseHarfBuzz()`.
- [x] (passed 2026-12-22, by the user: Forms & data and Overlays in the gallery; the time pickers' top-aligned digits, there since 11.x, became TASK-1110) Eyeball a form with placeholders, a DataGrid, and a modal against an 11.x screenshot — Fluent 12 restyled its own control themes, so a visual shift is expected somewhere.
- [x] (passed 2026-12-22, by the user) (from TASK-093) Render the gallery's chart demo (both series) and confirm axes, legend, colours and animation look right: SkiaSharp 2.88 to 3 is a rendering-engine major, and `ChartTests` only counts the series.

## Implementation plan

Not drafted: the re-measured recipe above was the plan, applied as written.

## Outcome (2026-12-22)

`Birko.Xaml.Core`, `.Avalonia`, `.Shell` and both test projects are on `net10.0`. `.Avalonia` / `.Shell` use Avalonia
12.2.2 (ColorPicker and Fluent 12.2.2, DataGrid 12.1.2) and LiveCharts 2.2.0, all pinned exactly (they floated on
`11.*`). `Birko.Xaml.Avalonia.Tests` is on `xunit.v3 3.2.2` with `xunit.runner.visualstudio` kept; `dotnet test` runs
all 454. `Birko.Xaml.Core.Tests` keeps xunit v2: it has no Avalonia, so nothing forces v3 there.

Code changes, all from the recipe: `Kanban.cs` (typed `DataFormat<KanbanCard>`, `DataTransfer`, `DoDragDropAsync`,
`e.DataTransfer`), `Ribbon.cs` (`this.GetPlatformSettings()`), `RibbonIconCentring.cs` (`TopLevel.GetTopLevel`). Tests:
`FocusChangedEventArgs`, `TopLevel.GetTopLevel` in four files, `Xunit.Abstractions` removed, and a `NextTab.From`
helper over `FocusManager.FindNextElement` for the three Tab-order lookups. One break the recipe did not have: Avalonia
12 adds `Avalonia.Controls.DrawerPlacement`, so the drawer test (added by TASK-095 after the re-measure) qualifies ours.
Consumers importing both namespaces will hit the same (noted for TASK-096 in the Avalonia CLAUDE.md).

**Screenshot gate:** 66 of 68 baselines matched Avalonia 11.3.23 unchanged, the chart included (SkiaSharp 2.88 to
3.119). Two failed at about 0.37% of pixels; both were inspected and re-baselined as Fluent 12 template changes:
- `datetime-fields.png`: the CalendarDatePicker's calendar glyph is redrawn. Nothing else in the frame moved.
- `task822-light.png`: ColorPicker 12 insets its swatch by 1 px (`Margin=1,1,0,1`, probed in the visual tree), which
  shows the dropdown button's Fluent background (`#33000000`) as a ring around it. That background was already there
  in 11 (the chevron area); our `BBorderBrush` on the picker never reached the inner button, then or now. So no token
  was lost; the look is upstream's. If we want the old flush swatch, that is a restyle, not part of this bump.

Verified: three consecutive full runs 454/454, Core 121/121, DesignTokens 67/67, `Birko.Framework.slnx` builds with 0
errors. The build has the 9 `Watermark` obsolete warnings and the `RibbonToggleCommand.IsPressed` CS0108 (TASK-094).

**Not done here, and why:** the human test plan needs the gallery, which is a consumer on `net8.0` / Avalonia 11 and
cannot build against this until TASK-096 moves it. So the task parks at verify. Landing this breaks the build of the
three consumers that reference `Birko.Xaml.*` from the working tree (Birko.Xaml.Gallery, BardStudio, Latent) until
TASK-096; Symbio does not reference them.
