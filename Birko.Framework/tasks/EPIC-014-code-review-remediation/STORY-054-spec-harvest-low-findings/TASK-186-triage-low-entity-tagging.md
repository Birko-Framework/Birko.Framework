---
id: TASK-186
parent: STORY-054
feature: FEATURE-014
# status: todo | in-progress | review (code done, sign-off pending) | blocked | done | cancelled
status: done
priority: P2
assignee: ai
created: 2026-08-09
depends-on: []
blocks: []
# findings: ids this task remediates, from a review/audit/spec-harvest pass (CR-* SEC-* SH-* VC-*)
findings: [SH-L088, SH-L089, SH-L090, SH-L091, SH-L092, SH-L093, SH-L094, SH-L095, SH-L096, SH-L097, SH-L098, SH-L099, SH-L100, SH-L101]
pr: null
github-issue: null
jira-key: null
---

# Triage the 14 low spec-harvest findings in `entity-tagging`

## Context

Filed by `/tasks intake --epic EPIC-014` on 2026-08-09, decomposing [[STORY-054]] — which held all
387 low findings as an unscheduled checklist. A checklist line is
filed, not scheduled: only `status: todo` **tasks** are ranked by `/tasks pick`, by the `Next up` snapshot,
or by [[fix-next]], so the whole backlog was invisible to every picker. This task owns the **14** findings
that fall in the `entity-tagging` area.

**Findings:** `SH-L088`–`SH-L101` (contiguous), detailed in
[`SPEC-HARVEST-FINDINGS-2026-07-30.md`](../SPEC-HARVEST-FINDINGS-2026-07-30.md) § Low severity →
`### area: entity-tagging`, lines 3556–3641.

**The contract under review** is specced in [`docs/specs/entity-tagging.md`](../../../docs/specs/entity-tagging.md), harvested from
1 source glob — `../Birko.Data.Tagging/**/*.cs`. Every one of
them points into a **sibling repo**, so a fix here normally lands as three commits in three repos (production,
regression suite, this file) per CLAUDE.md § Integration model.

**These are unverified harvester claims, not confirmed defects.** Confirm each against the code before fixing.
The prior to carry in comes from the only findings anyone has checked by hand: of 15 high findings verified at
harvest time, **12 held exactly and 3 needed their scope corrected**, 0 were outright refuted — so expect
roughly a quarter to be imprecise rather than wrong. Refuting on the record is a valid close; a finding
silently dropped is one the next sweep re-raises and someone re-litigates from scratch.

**Ordering constraint — the spec currently documents these defects as shipped behaviour.** The harvest specced
what the code *does*, defects included, which is exactly what let it find them. So a behavioural fix leaves
`docs/specs/entity-tagging.md` lying until `/specs regen entity-tagging` runs, and **that spec diff is the fix's evidence**.

## Acceptance criteria

- [x] All 14 findings are marked **confirmed**, **confirmed-narrower**, or **refuted** against the code,
      with the verdict and its evidence (`file:line` + the mechanism, not just the rule) written back into
      `SPEC-HARVEST-FINDINGS-2026-07-30.md`. Every `Verdict:` line names the specific code it traced
- [x] Confirmed findings are fixed with a regression test, or explicitly waived with a recorded reason.
      Findings sharing a root cause are fixed **together**, not one edit each
- [x] Each regression test is **red-verified**: reverting the fix fails it. Report the split as numbers, and
      name any test that passes either way as a contract pin rather than as evidence
- [x] Any behavioural fix is followed by `/specs regen entity-tagging`, with the spec diff reviewed as the change's
      evidence
- [x] A confirmed finding too large for this task is spawned via `/tasks spawn` — never left as a ticked box
      with the work undone
- [x] [[STORY-054]]'s **Progress** line and `finding-count` reflect this area's closed count

## Out of scope

- The other 373 low findings — they belong to the other 21 per-area tasks under [[STORY-054]].
- High-severity findings in this area — [[STORY-051]] owns those.
- Medium-severity findings in this area — [[TASK-166]] owns them. Where a fix closes both, do it once and
  cross-reference; don't split one edit across two tasks.
- **Test gaps.** Test coverage was explicitly out of scope for the harvest sweep, so a missing test is not a
  finding here — only a test a confirmed fix needs.
- Per-sub-repo spec trees, which would make this area's staleness measurable from its own repo — that's
  [[TASK-131]].

## Outcome (2026-12-30)

All 14 findings have verdicts, with evidence, in SPEC-HARVEST-FINDINGS-2026-07-30.md: 10 fixed or documented, 4 waived.
The service was reworked after the harvest (SH-H019's tenant re-checks, TASK-147, TASK-166), so several findings were
narrower than filed.

**Fixed.**
- **SH-L088:** a tag returned without its id is refused by name.
- **SH-L090:** the base stamps tag timestamps on create, and `PrevUpdatedAt` / `UpdatedAt` on update.
- **SH-L091 (narrower):** null `query`, `tagIds` and `entityIds` are refused by name.
- **SH-L092:** a search limit below 1 is refused.
- **SH-L094:** an entity's duplicate links read their tag once.
- **SH-L097:** the interface summary now matches the SH-H019 guard. It said reads were unguarded.
- **SH-L098:** get-or-create is documented.
- **SH-L099 (narrower):** attach-by-name's colour and group behaviour is documented.
- **SH-L100:** `TryAddScoped`.
- **SH-L101:** no false registration-order claim.

**Waived.**
- SH-L089 (narrower): foreign tags now throw, and only missing tags are skipped.
- SH-L093: paging is a feature.
- SH-L095 (narrower): attaching a missing tag throws; detach and delete stay idempotent.
- SH-L096: removing or generalising `ITaggable` is a feature or a break.

**Proof.** `Task186TaggingLowFindingsTests`, 5 tests. Each fix broken in turn fails its own test: L088, L090, L091,
L092, L094, L100. The documentation fixes need no test. The test double gained `SeedLink` and `Stored`. Tagging suite 55
of 55; no other project and no consumer under C:\Source imports the tagging service.

Respecced `entity-tagging`: search refusals, distinct-tag reads (two requirement titles and their scenarios rewritten,
because they asserted the old behaviour), DTO identity, timestamps, registration. STORY-054: 269 of 391 closed.

**Human test plan:** N/A — a library with no UI, fully covered by automated tests.

## Human test plan

Cannot be written yet: which steps a human adds depends on which findings survive triage. **Resolve this
section before `/tasks close`** — an absent plan is not an `N/A` one, and defaulting it parks the task on a
step that may not exist (SKILL.md § Lifecycle). Expected outcome for this area is
`N/A — fully covered by automated tests`, since it is a library contract with no UI surface; write that
explicitly with its reason rather than leaving the section as-is.

## Implementation plan

_Populated by `/tasks plan TASK-186` — leave empty until then._
