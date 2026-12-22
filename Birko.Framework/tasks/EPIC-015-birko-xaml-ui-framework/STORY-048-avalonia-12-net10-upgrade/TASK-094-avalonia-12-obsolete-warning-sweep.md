---
id: TASK-094
parent: STORY-048
feature: FEATURE-015
status: done
priority: P3
assignee: ai
created: 2026-07-29
depends-on: [TASK-092]
blocks: []
pr: null
github-issue: null
jira-key: null
---

# Clear the 28 Avalonia 12 obsolete warnings (`Watermark`, `Bitmap.Save`)

## Context

The Avalonia 12 bump (TASK-092) compiles with **28 warnings and 0 errors** — enumerated exactly from
the 2026-07-29 scratchpad build. None block anything, so they were deliberately split out to keep
TASK-092's diff reviewable. They matter because `CLAUDE.md` § Code Style holds new code to a
no-nullable-warnings bar, and a standing 28-warning baseline is how a real warning gets lost.

### 10 × `TextBox.Watermark` → `PlaceholderText`

Renamed in 12; old property kept `[Obsolete]`. Also `UseFloatingWatermark` → `UseFloatingPlaceholder`
(not currently used — check before assuming).

C# (`warning CS0618`):
- `Birko.Xaml.Avalonia/Controls/Form.cs:164, 194, 219, 226, 273, 330`
- `Birko.Xaml.Avalonia/Dialogs/DialogService.cs:126`

AXAML (`Avalonia warning AVLN5001`):
- `Birko.Xaml.Avalonia/Controls/Blocks.axaml:47`
- `Birko.Xaml.Shell/Views/ListPageView.axaml:13`
- `Birko.Xaml.Shell/Views/SplitPageView.axaml:10`

Pure rename — but check the restyled `TextBox` ControlTheme in `Inputs.axaml` for a
`Watermark`-targeting selector or `TemplateBinding`, which the grep for the property name alone
would miss.

### 18 × `Bitmap.Save(string, int?)` → the `BitmapEncoderOptions` overload

All in the screenshot-dumping tests, one call each in: `ChartTests:88`, `CommandPaletteTests:93`,
`DialogServiceTests:218`, `FormFieldTypesTests:283, 313, 342`, `FormModalTests:99`, `KanbanTests:104`,
`MarkdownEditorTests:76`, `MobileShellTests:94`, `ModalTests:71`, `ObjectTreeTests:78`,
`RibbonTests:141, 149`, `ShellTests:159, 287`, `TreeTests:84`, `XmlViewerTests:70`.

If **TASK-095** lands first, these call sites are already being reworked into the comparison helper —
fix them there instead of twice, and this task shrinks to the `Watermark` rename. Check TASK-095's
state before starting.

## Acceptance criteria

- [x] All `Watermark` usages moved to `PlaceholderText` (9 C# + 3 AXAML + the template binding, and 5 in tests); the restyled `TextBox` ControlTheme checked for selectors/bindings referencing the old name.
- [x] All 18 `Bitmap.Save` calls on the `BitmapEncoderOptions` overload — or routed through TASK-095's helper if that landed first.
- [x] `Birko.Xaml.Avalonia`, `Birko.Xaml.Shell` and `Birko.Xaml.Avalonia.Tests` build with **0 warnings**.
- [x] Suites still green: Avalonia 456 (Core and DesignTokens untouched by this change).
- [x] Placeholders still visibly render in forms, dialogs, list/split page search boxes and the command palette.

## Out of scope

- The bump itself (TASK-092) — this task assumes Avalonia 12 is already in.
- Any behavioural change to placeholder or screenshot semantics; rename + overload swap only.

## Human test plan

- [x] Open a form, the prompt dialog, a list page and a split page — form and prompt dialog passed 2026-12-22 (the user, in the gallery); split page shown by `shell.png`, unchanged after the rename; list page passed 2026-12-22 (the user saw its "Search…"; the box was cut off at the right, there since 11.x, and became TASK-1111). — every placeholder that showed text on 11.x still shows it (a missed ControlTheme selector fails silently, showing an empty box rather than throwing).

## Implementation plan

Not drafted: the Context lists the sites.

## Outcome (2026-12-22)

The counts above are from July; on Avalonia 12.2.2 today the three projects had **20 warnings**, all cleared, and they
now build with 0:

- **`Watermark` to `PlaceholderText`:** `Form.cs` (5), `RibbonFields.cs` (a `TextBox` and an `AutoCompleteBox`),
  `TagInput.cs`, `DialogService.cs`; AXAML `Blocks.axaml` (the command palette), `ListPageView`, `SplitPageView`; tests
  `RibbonFieldTests`, `TagInputTests` (2), `TextBoxThemeTests` (2). **Checked first, by a probe:** in 12 `WatermarkProperty`
  and `PlaceholderTextProperty` are the same object, on `TextBox` and `AutoCompleteBox`, so the rename cannot blank a
  placeholder. The restyled `TextBox` template in `Inputs.axaml` bound its placeholder TextBlock to
  `{TemplateBinding Watermark}`, which the AXAML compiler does not warn about; it now binds `PlaceholderText`. The part
  keeps its name `PART_Watermark`, since consumer styles may target it. `UseFloatingWatermark` is not used.
- **`Bitmap.Save`:** TASK-095 had already routed the 18 captures through `ScreenshotBaseline`, leaving two calls
  (`ScreenshotBaseline.Check`, `ChartTests.Drawn`), now `Save(ms, PngBitmapEncoderOptions.Default)`. The gate compares
  decoded pixels, so a different PNG compression cannot change a result.
- **CS0108, `RibbonToggleCommand.IsPressed` hiding `Button.IsPressed`:** renamed to `IsOn` rather than marked `new`.
  The class is `internal sealed`, so no public API moves (`Ribbon.IsPressed(id)` is unchanged). The clash was real:
  Avalonia 12 made `Button.IsPressed` (pointer held down) public, and after the rename the compiler showed two
  initializers binding to it. A third use, a property pattern `RibbonToggleCommand { IsPressed: true }` in
  `RibbonGalleries.cs` (which tile gets focus), would have kept compiling against the wrong property with no error. All
  three use `IsOn` now.

Verified: clean build 0 warnings, 0 errors; 456/456 twice; **no screenshot baseline changed**, and several show
placeholders (the date fields, the command palette's "Type a command…", the form modal), so they render as before.

Not done: making these warnings errors so the 0 stays 0 (`WarningsAsErrors` for CS0618 / CS0108 / AVLN5001) is a policy
choice for the user, not part of a rename. The consumers' own `Watermark` uses (Gallery 2, BardStudio 6, Latent 2) and the
Gallery's `Bitmap.Save` are consumer-side and out of scope here.

Parked at verify: the human plan (a person looking at a form, the prompt dialog, a list and a split page) is quick, and
the property being one object makes a blank placeholder very unlikely.
