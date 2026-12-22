---
id: TASK-1111
parent: STORY-048
feature: FEATURE-015
status: done
priority: P3
assignee: ai
created: 2026-12-22
depends-on: []
blocks: []
findings: [FIELD-1111]
pr: null
github-issue: null
jira-key: null
---

# The list page's search box shrinks to fit a narrow host

## Context

Reported by the user on 2026-12-22, reviewing the gallery's Mobile shell for TASK-094: the list page's search box is cut
off at the right edge. Already so on Avalonia 11 (`mobile-shell.png` at 0ff62a13). The toolbar was a horizontal
`StackPanel` with a fixed `Width="220"` search box, so on a phone-width host the row runs past the edge.

The user's decision (FEATURE-015 D15): **shrink to fit**. The box takes the width left after New / Edit / Delete, up to
220 px, on the same row; a wide page looks as before. Rejected: wrapping to its own row, and always a full-width row.

## Acceptance criteria

- [x] On a narrow host the search box ends inside the toolbar.
- [x] On a wide host it is 220 px and the buttons sit where they did (no screenshot of a wide page changes).
- [x] A regression test fails on the old layout.

## Human test plan

- [x] (passed 2026-12-22, by the user) In the gallery's Mobile shell, the list page's search box ends inside the phone frame, and typing in it works.

## Outcome (2026-12-22)

`ListPageView.axaml`: the toolbar is a two-column `Grid`. The buttons keep their own `StackPanel` (spacing 8), and the
search box sits in a `*` column capped at 228 (8 of spacing + 220), with `MaxWidth="220"` on the box. Two drafts were
dropped on measurement: an all-columns grid moved Edit / Delete / search by about 1 px (it rounds each column, the
`StackPanel` accumulated fractions) and failed `ribbon-shell.png`; and without the box's own cap the star column rounded
it to 221.

Tests (`ShellTests.cs`, `ListPageToolbarTests`): at 330 px the box ends inside the toolbar, narrower than 220 but over
40; at 900 px it is 220. On the old layout (the names added) the narrow test fails, ending at 435 in a 330 toolbar; the
wide test passes on both and is a contract pin for the unchanged desktop look.

`mobile-shell.png` re-baselined to the fixed layout. Worth knowing: the old baseline still passed against the fix, since
the box's right edge is under 0.1% of that frame, so the gate alone would not have caught this; the narrow test does.
459/459 twice.
