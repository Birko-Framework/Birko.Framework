---
id: TASK-177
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
findings: [SH-L055, SH-L056, SH-L057, SH-L058, SH-L059, SH-L060, SH-L061, SH-L062, SH-L063, SH-L064, SH-L065, SH-L066, SH-L067, SH-L068, SH-L069, SH-L070, SH-L071, SH-L072, SH-L073, SH-L074, SH-L075, SH-L076, SH-L077]
pr: null
github-issue: null
jira-key: null
---

# Triage the 23 low spec-harvest findings in `data-sync`

## Context

Filed by `/tasks intake --epic EPIC-014` on 2026-08-09, decomposing [[STORY-054]] — which held all
387 low findings as an unscheduled checklist. A checklist line is
filed, not scheduled: only `status: todo` **tasks** are ranked by `/tasks pick`, by the `Next up` snapshot,
or by [[fix-next]], so the whole backlog was invisible to every picker. This task owns the **23** findings
that fall in the `data-sync` area.

**Findings:** `SH-L055`–`SH-L077` (contiguous), detailed in
[`SPEC-HARVEST-FINDINGS-2026-07-30.md`](../SPEC-HARVEST-FINDINGS-2026-07-30.md) § Low severity →
`### area: data-sync`, lines 3354–3493.

**The contract under review** is specced in [`docs/specs/data-sync.md`](../../../docs/specs/data-sync.md), harvested from
9 source globs — `../Birko.Data.Sync/**/*.cs`, `../Birko.Data.Sync.Sql/**/*.cs`, `../Birko.Data.Sync.ElasticSearch/**/*.cs`, and 6 more. Every one of
them points into a **sibling repo**, so a fix here normally lands as three commits in three repos (production,
regression suite, this file) per CLAUDE.md § Integration model.

**These are unverified harvester claims, not confirmed defects.** Confirm each against the code before fixing.
The prior to carry in comes from the only findings anyone has checked by hand: of 15 high findings verified at
harvest time, **12 held exactly and 3 needed their scope corrected**, 0 were outright refuted — so expect
roughly a quarter to be imprecise rather than wrong. Refuting on the record is a valid close; a finding
silently dropped is one the next sweep re-raises and someone re-litigates from scratch.

**Ordering constraint — the spec currently documents these defects as shipped behaviour.** The harvest specced
what the code *does*, defects included, which is exactly what let it find them. So a behavioural fix leaves
`docs/specs/data-sync.md` lying until `/specs regen data-sync` runs, and **that spec diff is the fix's evidence**.

## Acceptance criteria

- [x] All 23 findings are marked **confirmed**, **confirmed-narrower**, or **refuted** against the code,
      with the verdict and its evidence (`file:line` + the mechanism, not just the rule) written back into
      `SPEC-HARVEST-FINDINGS-2026-07-30.md`. Every `Verdict:` line names the specific code it traced
- [x] Confirmed findings are fixed with a regression test, or explicitly waived with a recorded reason.
      Findings sharing a root cause are fixed **together**, not one edit each
- [x] Each regression test is **red-verified**: reverting the fix fails it. Report the split as numbers, and
      name any test that passes either way as a contract pin rather than as evidence
- [x] Any behavioural fix is followed by `/specs regen data-sync`, with the spec diff reviewed as the change's
      evidence
- [x] A confirmed finding too large for this task is spawned via `/tasks spawn` — never left as a ticked box
      with the work undone
- [x] [[STORY-054]]'s **Progress** line and `finding-count` reflect this area's closed count

## Out of scope

- The other 364 low findings — they belong to the other 21 per-area tasks under [[STORY-054]].
- High-severity findings in this area — [[STORY-051]] owns those.
- Medium-severity findings in this area — [[TASK-157]] owns them. Where a fix closes both, do it once and
  cross-reference; don't split one edit across two tasks.
- **Test gaps.** Test coverage was explicitly out of scope for the harvest sweep, so a missing test is not a
  finding here — only a test a confirmed fix needs.
- Per-sub-repo spec trees, which would make this area's staleness measurable from its own repo — that's
  [[TASK-131]].

## Outcome (2026-12-31)

All 23 findings have verdicts, with evidence, in SPEC-HARVEST-FINDINGS-2026-07-30.md:
- 11 fixed (SH-L061 narrower).
- 2 documented: SH-L056, `ThrowException` fails the item; SH-L066, `Clear()` empties only the waiting records.
- 3 waived:
  - SH-L059: `Metadata` is a persisted field.
  - SH-L060: CR-L207 kept `SkipPreview`.
  - SH-L077: an API shape that gives no wrong answer.
- 2 already fixed: SH-L063 and L068.
- 4 obsolete: SH-L069 to L072. The per-backend packages were replaced by one store (TASK-1041).
- 1 refuted: SH-L065. `TenantSyncQueue` calls the overload; removing it broke that build, so it was restored.

**Sync.**
- **SH-L055:** a cancellation inside an item stops the batch and is not that item's error. `SyncResult.Cancelled` is
  new; `Success` stays error-driven, as CR-H099 decided.
- **SH-L057:** progress carries the counters.
- **SH-L058:** `TotalItems` counts each entity once.
- **SH-L061:** the sync fetch observes its token.
- **SH-L062:** dead locals are gone.
- **SH-L064:** `UpdatedAt` is resolved once.
- **SH-L067:** the last-sync read runs once.

**Aggregates.**
- **SH-L073:** `Through()` on a `HasOne` is refused.
- **SH-L074:** a null from the provider is refused by name.
- **SH-L075:** the sync flatten and expand are eager.
- **SH-L076:** a one-to-one with several children is refused.

**Proof.** `Task177SyncLowFindingsTests` (3, one with a counting lazy store) and `Task177AggregatesLowFindingsTests` (4).
Each fix broken in turn fails its own test: L055 (the catch and the flag), L057, L058, L067, L073, L074, L075, L076. The
first L067 and L074 breaks did not compile, so they were redone as real reverts and re-proved. SH-L062 and L064 change no
behaviour.

Regression: Birko.Data.Sync.Tests 101 of 101, Sync.StoreFactory.Tests 80 of 80, Sync.Tenant.Tests 43 of 43,
Aggregates.Tests 66 of 66 (the four importers).

Respecced `data-sync`. Rewritten because they asserted the old behaviour: the requirement title for progress, and the
scenarios for zero counters, the inflated total, the fetch token, `Through` on `HasOne`, and the one-to-one first match.
Added: the cancelled-item scenario and the queue-key note.

STORY-054: 391 of 391 closed.

**Human test plan:** N/A — a library with no UI, fully covered by automated tests.

## Human test plan

Cannot be written yet: which steps a human adds depends on which findings survive triage. **Resolve this
section before `/tasks close`** — an absent plan is not an `N/A` one, and defaulting it parks the task on a
step that may not exist (SKILL.md § Lifecycle). Expected outcome for this area is
`N/A — fully covered by automated tests`, since it is a library contract with no UI surface; write that
explicitly with its reason rather than leaving the section as-is.

## Implementation plan

_Populated by `/tasks plan TASK-177` — leave empty until then._
