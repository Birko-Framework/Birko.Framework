---
id: TASK-1127
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
priority: P3
assignee: ai
created: 2026-12-23
depends-on: []
blocks: []
findings: [SH-R1223-05]
pr: null
github-issue: null
jira-key: null
---

# ToolOutput's cut can split a surrogate pair, leaving invalid text

## Context

Read from code: `ToolOutput.Cap` and `CapHeadAndTail` cut by UTF-16 index, so a cut can land between the two halves of an emoji; a lone half is invalid JSON when the result is sent. `ConversationWindow` already guards exactly this for its note.

Spec area: `llm-provider-and-agents`. Filed from the 2026-12-23 spec regen ([[EPIC-025]]).

## Acceptance criteria

- [x] Reproduced with an emoji at the cut point, or closed
- [x] If real: no cut leaves a lone surrogate (reuse ConversationWindow's guard), with a test

## Outcome (2026-12-23)

**Real.** A result of emoji cut at any cap left half a surrogate pair at the cut, on the old code for every cap tested
with `Cap` and `CapHeadAndTail` alike (a lone half is invalid in the JSON the result is sent in).

**Fix** (`Birko.AI/Tools/ToolOutput.cs`, with TASK-1126): the same guard as `ConversationWindow`: a cut that would end on
a high surrogate keeps one character less, and the kept end never starts on a low surrogate. The note counts what was
kept.

**Pinned:** `Cap_never_splits_an_emoji` / `CapHeadAndTail_never_splits_an_emoji` over 15 caps, failing on the old code
(43 of 64 with TASK-1126's cases). Birko.AI 273/273. Spec `llm-provider-and-agents` respecced.

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
