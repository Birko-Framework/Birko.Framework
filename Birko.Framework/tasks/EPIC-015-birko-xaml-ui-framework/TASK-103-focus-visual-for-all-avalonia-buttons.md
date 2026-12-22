---
id: TASK-103
parent: EPIC-015
feature: FEATURE-015
status: done
priority: P2
assignee: ai
created: 2026-07-30
depends-on: []
blocks: []
pr: null
github-issue: null
jira-key: null
---

# Every Avalonia control needs a focus visual — `Buttons.axaml` has none

## Context

Found during TASK-100's keyboard pass, and it is the root cause of two separate "Tab is broken" reports
that were not Tab being broken at all.

`Birko.Xaml.Avalonia/Themes/Buttons.axaml` styles no `:focus` state. Neither do most of the other
control theme files — only `Inputs.axaml` has one. So **keyboard focus is invisible on every button in
every consumer app.** The web side has had `--b-focus-ring` throughout; the token exists in
`tokens.json` and in the generated CSS, but is **never emitted to AXAML**, which is how the gap survived
the design-token parity gates.

**Why this is a defect and not polish.** WCAG 2.4.7 (Focus Visible) is a Level AA criterion. An app built
on Birko.Xaml is currently unusable by keyboard-only users not because navigation is broken but because
there is no way to tell where you are. Both reports it produced looked like navigation bugs:

1. "Tab only swipes between the 4 theme buttons, it never lands on the ribbon" — it did land on the
   ribbon, invisibly, all along. TASK-100 added a ribbon-scoped focus ring and the report resolved.
2. "Tab on the last command returns to the theme buttons and stays on them" — the same illusion one level
   out. Focus leaves the ribbon and moves through the gallery's tab headers and content, all of which take
   focus invisibly; the theme buttons are the only stop where anything is visible, so focus appears to
   return there and stop.

The second report is *still open* precisely because this task is not done. It is not a gallery bug, and
patching the gallery would hide it rather than fix it.

**Scope note on why this is separate from TASK-100.** TASK-100 gave the ribbon's own buttons a focus ring
because the ribbon could not be signed off without one. That was deliberately scoped: a focus visual on
`Buttons.axaml` changes the appearance of **every button in every consumer**, which is a framework-wide
visual change that deserves its own review rather than arriving as a side effect of a ribbon story.

## Acceptance criteria

- [x] `--b-focus-ring` (and any related focus tokens) are **emitted to AXAML** by `Birko.DesignTokens`,
      not just to CSS. Guarded by `AxamlParityTests` like the rest of the generated dictionaries.
- [x] `Buttons.axaml` gives every button variant a visible `:focus-visible` indicator using that token.
- [x] Sweep the remaining control theme files for the same gap and fix each: anything focusable must show
      it. Enumerate what was checked, so "we looked at buttons only" is not the outcome.
- [x] The indicator does **not change layout** — constant border thickness or an outside-drawn adorner. A
      focus ring that resizes its control reflows its row, which for the ribbon would break the scaling in
      STORY-049. TASK-100's ribbon ring keeps thickness constant and changes only the brush; follow that.
- [x] Prefer `:focus-visible` over `:focus` so a mouse click does not leave a ring behind, matching the web.
- [x] Contrast: the ring must be visible against every theme's button backgrounds — all four themes,
      including the primary/filled variants where the ring sits on a saturated fill rather than the page
      background. Check contrast rather than eyeballing one theme.
- [x] The ribbon's task-scoped ring in `Ribbon.cs` (`AddFocusRing`, plus its `FocusRingFallback`) is
      **removed** in favour of the theme-level one, or explicitly kept with a recorded reason. Two
      mechanisms for one thing is how they drift.
- [x] Coverage in `Birko.Xaml.Avalonia.Tests`, and it must assert the **outcome** — a focused control looks
      different from an unfocused one, and its bounds are unchanged. Mutation-check it: TASK-100's whole
      lesson was that a test asserting the mechanism passes while the user cannot use the app.

## Out of scope

- **KeyTips / Alt accelerators** — still a separate shell-wide keyboard story (noted in TASK-100).
- Changing tab-order behaviour anywhere. Traversal is correct; only its visibility is missing.
- The web side, which already has this.
- Focus visuals for the Shell's chrome beyond what the token change covers, if that turns out to need its
  own design pass — split it out rather than growing this task.

## Human test plan

- [x] (passed 2026-12-22, by the user, in the gallery) `Birko.Xaml.Gallery` — from the address of the first control, Tab all the way through the window and
      confirm **every** stop is visible: theme buttons, tab headers, controls inside a tab, the ribbon.
      This is the report that is still open; it should resolve without any gallery change.
- [x] (passed 2026-12-22, by the user, in the gallery) Repeat in each of the four themes, watching for a ring that vanishes on a filled/primary button.
- [x] (passed 2026-12-22, by the user, in the gallery) Click a button with the mouse. Expected: no lingering ring (the `:focus-visible` criterion).
- [x] (passed 2026-12-22, by the user, in the gallery) Confirm nothing shifts position when focus arrives — particularly a ribbon row at a width where
      groups are scaled, where a reflow would be visible as the row re-deciding its variants.

## Implementation plan

Decided 2026-12-22 (FEATURE-015 D17, after two rendered previews): the ring is TASK-983's web ring "G" (1 px line +
tight 4 px glow, per-theme colours) **set 2 px out from the control**. Spiked and proven the same day:

1. **Emit the ring to AXAML.** `AxamlEmitter` translates the four `--b-focus-ring*` CSS box-shadows into Avalonia
   `BoxShadows` resources (`BFocusRing`, `BFocusRingDanger`, `BFocusRingInset`, `BFocusRingDangerInset`): `px` dropped,
   colours as `#AARRGGBB`, and the shadow order **reversed**, since Avalonia paints the last shadow on top while CSS paints
   the first. Regenerate; `AxamlParityTests` keeps the committed files equal to what `tokens.json` produces. No CSS change.
2. **One ring for every focusable control**, through Avalonia's `FocusAdorner`: shown only for keyboard focus (the web's
   `:focus-visible`), drawn in the adorner layer (no layout change). The template is a transparent `Border` 2 px larger
   than the control (`Margin=-2`, so the gap shows the real background behind it, over any surface), `BoxShadow =
   {DynamicResource BFocusRing}`, `AdornerLayer.IsClipEnabled=False` (the adorner layer clips to the control by default:
   measured, only the ring's corners showed), corners = the control's `CornerRadius` + 2. Set once at theme level.
3. **Sweep** every focusable control the theme styles, Tab-focusing each and capturing it: Button, ToggleButton,
   RepeatButton, CheckBox, RadioButton, ToggleSwitch, Slider, ComboBox, TextBox / AutoCompleteBox (their own focus border:
   keep or add, decided by looking), NumericUpDown, CalendarDatePicker, TimePicker, ColorPicker, ListBoxItem, TabItem,
   TreeViewItem, Expander, DataGrid, Hyperlink-style buttons, the ribbon's buttons, the Birko composites. Each one listed
   in the Outcome with what it shows; Fluent focus visuals that double up are removed.
4. **Ribbon:** `AddFocusRing` / `FocusRingFallback` removed in favour of the theme-level ring, its tests moved to the
   outcome form below; or kept with a recorded reason.
5. **Tests (outcome, mutation-checked):** for a representative set, Tab focus changes the pixels around the control and
   leaves its bounds unchanged; a pointer focus draws nothing; the ring resolves per theme. Contrast: the line against the
   page in all four themes (TASK-983 measured 3.64:1 and up; the gap means the line sits on the page, not on the fill).
6. Screenshot baselines re-checked; CLAUDE.md docs; Recent Updates (every consumer's focus look changes).

## Outcome (2026-12-22)

**The look** was the user's, from two rendered previews in all four themes (FEATURE-015 D17): TASK-983's web ring "G"
(1 px line + tight 4 px glow, per-theme colours) set 2 px out from the control. A first preview led to "the hard gap
ring on both"; the user recalled the web ring had been decided in November with that ring set aside, and a second preview
put G beside G-with-a-gap. The web half is [[TASK-1113]].

**Tokens.** `AxamlEmitter` emits the four `--b-focus-ring*` tokens as `BoxShadows` (`BFocusRing`, `-Danger`, `-Inset`,
`-DangerInset`), with `px` dropped, `#AARRGGBB` colours and the order reversed (CSS paints the first shadow on top, Avalonia
the last). Finstat keeps TASK-983's deeper line and lighter glow. Written through the emitter only, so Birko.Web's CSS was
not touched; `AxamlParityTests` and the new emitter tests guard it (73/73; removing the reversal fails 6).

**The ring.** `Controls/FocusRing.axaml`: `BFocusAdorner`, a transparent `Border` with `Margin=-2` carrying `BFocusRing`, so
the gap is the real background (no painted page colour, so it works over any surface), corners concentric with the
control (`FocusRingCornerRadius`; a square Finstat control stays square). Through `FocusAdorner`, Avalonia draws it only for
Tab / arrow focus (measured: Tab and Directional yes, Pointer and Unspecified no) and in the adorner layer, which clipped
it to the control until `AdornerLayer.IsClipEnabled=False` (measured: only its corners showed).

**Sweep** (every focusable control Birko themes, `FocusRingTests`): Button (filled and ghost), CheckBox, RadioButton,
ToggleSwitch, Slider, ComboBox, TimePicker (on its flyout button, the part that takes focus), ListBoxItem, TabItem,
TreeViewItem, the Expander header, BToolbarButton, BToolbarToggle, BBreadcrumbLink, and the ribbon's buttons: ring.
Measured and left as they are, none invisible: TextBox, AutoCompleteBox, NumericUpDown and CalendarDatePicker change
their border to `BBorderFocus` (and show a caret); ColorPicker's button and a plain ToggleButton (no Birko theme) show
Fluent's focus visual inside the control. Not focusable as such: ComboBoxItem / MenuItem (highlighted in their popup),
ProgressBar, ToolTip, Carousel, TabControl / TreeView (their items take focus).

**Ribbon.** `AddFocusRing` keeps the 2 px transparent border it reserved (the ribbon's row metrics, STORY-049's scaling and
the pressed frame inside it, were measured with it) and now binds the theme's `BFocusAdorner` instead of swapping the border
to the primary colour on focus; `FocusRingFallback` is gone. Focus the ribbon moves itself (the gallery grid's tile on
open, back to a tile's row, after a tab rebuild, a rescale or a flyout closing) now follows the last input
(`MovedFocusMethod`, from window-level key / pointer listeners that see handled events too): no ring after a click, a
ring after a key. The gallery also had to take focus off a tile the flyout had already focused, or the method changed
nothing. `ribbon-gallery-grid.png` re-baselined: the old focus border around the selected tile is gone (looked at).

**Tests.** `FocusRingTests`: 15 controls draw a ring outside and keep their bounds and position; a pointer focus draws
nothing (Button, CheckBox, TabItem); `BFocusRing` resolves per theme. With the ring's shadow removed all 15 fail.
`RibbonGalleryTests.Opening_the_grid_focuses_its_tile_as_the_last_input_did`: fails with the old always-Directional focus
(a ring after a click), and failed its keyboard half before the re-focus fix. The two ribbon focus tests moved from
"the border brush changed" to the pixel band. 484/484 twice; DesignTokens 73/73; the solution and the three consumers build.

**Contrast:** the gap puts the line on the page, never on the control's fill, so TASK-983's measurement applies: the line
3.64–15.53:1 against the page and the secondary surface in every theme.


**Code review (medium), five findings, all confirmed and fixed:**
1. *An expanded tree node ringed its whole subtree* (its bounds hold its children). The TreeViewItem has no FocusAdorner
   now; `PART_FocusRing` in its template draws the **inset** form inside the header row. Outside it was cut away: rows sit
   edge to edge and the tree's item panel clips each one. `An_expanded_tree_node_rings_its_own_row_not_its_children`.
2. *With the adorner clip off, a ring escaped its ScrollViewer* and painted over the UI around a list.
   `FocusRing.ClipToViewport` clips the ring to the ScrollContentPresenters around the control (not to Avalonia's effective
   viewport, which also counts every clipping parent and erased the Expander's and TimePicker's rings: measured).
   `A_focused_item_scrolled_partly_out_of_view_paints_no_ring_outside_the_list` fails without the clip (an item scrolled far
   away is recycled, ring and all, so the test half-hides it).
3. *Without the theme the ribbon had no indicator* (the old fallback brush's rule). `FocusAdornerOrFallback`: a built-in
   copy of the light ring. `Without_the_theme_the_ribbon_still_has_a_ring`.
4. *The last input missed the flyouts* (each is its own TopLevel). Tracked app-wide by class handlers on every TopLevel.
5. *After Escape the button got focus with no ring* (`Focus()` is "unspecified"). The four paths go through
   `FocusAsLastInput`, which also takes focus off first: a closing popup hands focus back to its button by itself, and a
   second focus call on it changes nothing (why the Escape test failed until then). The Escape test now focuses into the
   flyout first, as a keyboard user is, and fails with the plain `Focus()` back.
The gallery screenshot test starts from a click, since the last input is app-wide. 486/486 twice.

Not done here: the web's ring ([[TASK-1113]]).

## Later

- 2026-12-22 — **A review finding, falsified by measurement (from TASK-672's review).** It said `FocusAsLastInput` could
  leave nothing focused when its control can no longer take focus (detached, or not focusable while still `IsFocused`).
  Measured in the headless app: Avalonia drops focus from a control the moment it is disabled, hidden or removed
  (`IsFocused` false, nothing focused), and the helper clears only a control that has focus, so it never clears focus
  away from a control that could not take it back. Recorded rather than "fixed"; the assumption is pinned by
  `FocusRingTests.A_control_that_cannot_take_focus_no_longer_has_it` (3 cases), and the helper's comment says so. Its
  other point stands as documented behaviour: that round trip fires the control's LostFocus / GotFocus.
