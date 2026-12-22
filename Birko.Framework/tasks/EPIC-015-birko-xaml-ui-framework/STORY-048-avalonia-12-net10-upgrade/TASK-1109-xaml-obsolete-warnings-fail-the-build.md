---
id: TASK-1109
parent: STORY-048
feature: FEATURE-015
status: done
priority: P3
assignee: ai
created: 2026-12-22
depends-on: [TASK-094]
blocks: []
pr: null
github-issue: null
jira-key: null
---

# The Birko.Xaml projects fail the build on an obsolete API or a hidden member

## Context

TASK-094 brought `Birko.Xaml.Core`, `.Avalonia`, `.Shell` and `Birko.Xaml.Avalonia.Tests` to 0 warnings. Nothing kept
them there: 20 had piled up unnoticed, and one of them (CS0108, `RibbonToggleCommand.IsPressed` hiding
`Button.IsPressed`) was a real bug risk. The user's decision (2026-12-22): make these warnings errors in those four
projects only. The rest of the framework (~790 warnings) is not in scope.

## Acceptance criteria

- [x] CS0618 (obsolete API, C#), AVLN5001 (obsolete API, AXAML) and CS0108 (member hiding a base one) are errors in the four projects.
- [x] Each is shown to fail the build: a `Watermark` in `DialogService.cs` (CS0618), a `Watermark` in `ListPageView.axaml` (AVLN5001), and a class whose `IsPressed` hides `Button.IsPressed` (CS0108); all three probes removed.
- [x] The clean tree still builds: the solution, the suite (456/456), and the three consumers that compile these projects (Gallery, BardStudio, Latent).

## Human test plan

N/A — fully covered by automated tests.

## Outcome (2026-12-22)

`<WarningsAsErrors>$(WarningsAsErrors);CS0618;CS0108;AVLN5001</WarningsAsErrors>` in each of the four `.csproj` files,
with a comment naming this task. Avalonia's AXAML compiler honours it: the AXAML probe failed as `Avalonia error
AVLN5001`. Because the framework pins Avalonia exactly (12.2.2), a newly obsolete API can only arrive through a
deliberate Avalonia upgrade, which is when it should surface. A consumer compiling these projects through a
`ProjectReference` gets the same rule for them, not for its own code.
