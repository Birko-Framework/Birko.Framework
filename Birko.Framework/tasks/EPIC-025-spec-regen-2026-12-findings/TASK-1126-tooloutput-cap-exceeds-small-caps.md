---
id: TASK-1126
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
priority: P3
assignee: ai
created: 2026-12-23
depends-on: []
blocks: []
findings: [SH-R1223-04]
pr: null
github-issue: null
jira-key: null
---

# ToolOutput.Cap exceeds a small cap: below about 250 characters the note alone is longer than the room left

## Context

Read from code: `ToolOutput.Cap` and `CapHeadAndTail` promise the result, note included, never exceeds the cap, but for small caps the reserve leaves less room than the note needs, so the result is longer than the cap.

Spec area: `llm-provider-and-agents`. Filed from the 2026-12-23 spec regen ([[EPIC-025]]).

## Acceptance criteria

- [x] Reproduced with caps around 50, 100 and 250, or closed
- [x] If real: the result never exceeds the cap at any size (a shorter note, or a documented minimum cap that is refused below), with tests at the boundaries

## Outcome (2026-12-23)

**Real.** Measured on the old code with a 5,000-character result: at cap 100, `Cap` returned 133 characters and
`CapHeadAndTail` 200 (its note reserve was a fixed 240).

**Fix** (`Birko.AI/Tools/ToolOutput.cs`, one change with TASK-1127): the kept text shrinks until text and note fit; when
the full note leaves no text a short `"\n[cut]"` note is used (`"\n[…]\n"` between start and end), and when even that
does not fit, the text alone, cut to the cap. A documented minimum cap was the alternative and was rejected: an agent
option a caller sets low would then throw at run time, where a short note costs nothing.

**Pinned:** `Task1126And1127ToolOutputCapTests`: `Cap_never_exceeds_the_cap` / `CapHeadAndTail_never_exceeds_the_cap` over
15 caps from 1 to 4,999. Together with TASK-1127's cases, 43 of 64 fail on the old code; the still-passing ones (caps
large enough for the full note, unchanged text, the note's wording) are contract pins. Birko.AI 273/273. Spec
`llm-provider-and-agents` respecced.

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
