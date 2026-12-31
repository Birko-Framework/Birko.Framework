---
id: TASK-1169
parent: EPIC-015
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: ai
created: 2026-12-30
depends-on: []
blocks: []
related: []
findings: [FIELD-LATENT-2026-12-30]
pr: null
github-issue: null
jira-key: null
---

# The closed BComboBox shows the chosen item's ToString instead of its item template

## Context

Reported by the Latent session on 2026-12-30; Latent's owner saw it. Filed and fixed by the user's decision (2026-12-30).

A ComboBox bound to `BirkoThemes.All` with an `ItemTemplate` showing `ThemeInfo.Label` displays the whole `ThemeInfo` record
text in the closed box. The Birko ComboBox theme (`Birko.Xaml.Avalonia/Controls/Inputs.axaml`) shows the selection through a
`ContentControl` with `Content="{TemplateBinding SelectionBoxItem}"` and no `ContentTemplate`. So an `ItemTemplate` applies
to the drop-down rows only, and the closed box falls back to `ToString()`. Latent works around it for its own record with a
`ToString` override; `ThemeInfo` it cannot fix.

## Acceptance criteria

- [x] The closed box renders the selected item with the ComboBox's item template, the same template the rows use
- [x] A headless test: an `ItemTemplate` showing one property, an item selected, and the closed box's text is that property,
      not `ToString()`. Red without the fix
- [x] The screenshot baselines still match (or a changed one is reviewed and re-baselined)
- [ ] Latent told

## Outcome (2026-12-30)

**The defect.** The Birko ComboBox theme showed the closed box's selection through a `ContentControl` with
`Content="{TemplateBinding SelectionBoxItem}"` and no template. So an `ItemTemplate` styled the drop-down rows only, and
the closed box showed the item's `ToString()`, as Latent saw with `ThemeInfo`.

**The fix.** One attribute: `ContentTemplate="{TemplateBinding SelectionBoxItemTemplate}"`, as Avalonia's own ComboBox
does. `SelectionBoxItemTemplate` falls back to `ItemTemplate`, so the closed box and the rows render alike.

**Proof.** `Task1169ComboBoxSelectionTemplateTests`, headless: a record item with an `ItemTemplate` showing its label.
- Before the fix it failed with exactly the report: the closed box read `Theme { Key = dark, Label = Dark }`.
- After the fix it reads `Dark`.

**Suites.** Avalonia 537 of 538, Xaml.Core 121 of 121. The one failure, `Capture_datetime_fields_screenshot`, fails the
same way with this change reverted. Its diff marks only the date pickers' calendar icons, which render today's day of the
month, so that baseline breaks every day; filed as [[TASK-1170]]. No ComboBox baseline changed: a ComboBox with no item
template renders as before.

**Status verify:** the human test plan (the Gallery's ComboBox, or Latent's theme picker) is the user's to run. Latent is
told.

## Human test plan

1. Run the Gallery (`dotnet run` in Birko.Xaml.Gallery) and open the ComboBox card.
2. Pick a theme in a ComboBox whose items have an item template (or Latent's theme picker).
3. Close the drop-down: the closed box shows the same label as the row, not a type name or record text.

## Sign-off

2026-12-31: the human test plan was run by the user in the Birko.Xaml Gallery and passed. The Gallery had no templated ComboBox, so one was added to its ComboBox card (Gallery repo, swatch items with a dot and a name). The closed box shows the row's template.
