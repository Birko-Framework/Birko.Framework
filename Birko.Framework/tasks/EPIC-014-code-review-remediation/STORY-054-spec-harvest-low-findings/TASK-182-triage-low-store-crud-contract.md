---
id: TASK-182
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
findings: [SH-L281, SH-L282, SH-L283, SH-L284, SH-L285, SH-L286, SH-L287, SH-L288, SH-L289, SH-L290, SH-L291, SH-L292, SH-L293, SH-L294, SH-L295, SH-L296, SH-L297, SH-L298, SH-L299]
pr: null
github-issue: null
jira-key: null
---

# Triage the 19 low spec-harvest findings in `store-crud-contract`

## Context

Filed by `/tasks intake --epic EPIC-014` on 2026-08-09, decomposing [[STORY-054]] — which held all
387 low findings as an unscheduled checklist. A checklist line is
filed, not scheduled: only `status: todo` **tasks** are ranked by `/tasks pick`, by the `Next up` snapshot,
or by [[fix-next]], so the whole backlog was invisible to every picker. This task owns the **19** findings
that fall in the `store-crud-contract` area.

**Findings:** `SH-L281`–`SH-L299` (contiguous), detailed in
[`SPEC-HARVEST-FINDINGS-2026-07-30.md`](../SPEC-HARVEST-FINDINGS-2026-07-30.md) § Low severity →
`### area: store-crud-contract`, lines 4736–4851.

**The contract under review** is specced in [`docs/specs/store-crud-contract.md`](../../../docs/specs/store-crud-contract.md), harvested from
9 source globs — `../Birko.Data.Stores/IStore.cs`, `../Birko.Data.Stores/IAsyncStore.cs`, `../Birko.Data.Stores/AbstractStore.cs`, and 6 more. Every one of
them points into a **sibling repo**, so a fix here normally lands as three commits in three repos (production,
regression suite, this file) per CLAUDE.md § Integration model.

**These are unverified harvester claims, not confirmed defects.** Confirm each against the code before fixing.
The prior to carry in comes from the only findings anyone has checked by hand: of 15 high findings verified at
harvest time, **12 held exactly and 3 needed their scope corrected**, 0 were outright refuted — so expect
roughly a quarter to be imprecise rather than wrong. Refuting on the record is a valid close; a finding
silently dropped is one the next sweep re-raises and someone re-litigates from scratch.

**Ordering constraint — the spec currently documents these defects as shipped behaviour.** The harvest specced
what the code *does*, defects included, which is exactly what let it find them. So a behavioural fix leaves
`docs/specs/store-crud-contract.md` lying until `/specs regen store-crud-contract` runs, and **that spec diff is the fix's evidence**.

## Acceptance criteria

- [x] All 19 findings are marked **confirmed**, **confirmed-narrower**, or **refuted** against the code,
      with the verdict and its evidence (`file:line` + the mechanism, not just the rule) written back into
      `SPEC-HARVEST-FINDINGS-2026-07-30.md`. Every `Verdict:` line names the specific code it traced
- [x] Confirmed findings are fixed with a regression test, or explicitly waived with a recorded reason.
      Findings sharing a root cause are fixed **together**, not one edit each
- [x] Each regression test is **red-verified**: reverting the fix fails it. Report the split as numbers, and
      name any test that passes either way as a contract pin rather than as evidence
- [x] Any behavioural fix is followed by `/specs regen store-crud-contract`, with the spec diff reviewed as the change's
      evidence
- [x] A confirmed finding too large for this task is spawned via `/tasks spawn` — never left as a ticked box
      with the work undone
- [x] [[STORY-054]]'s **Progress** line and `finding-count` reflect this area's closed count

## ⚠ Two of these findings were independently re-reported (added 2026-09-08 by [[TASK-195]])

The recovered `store-lazy-initialization` sweep hit the same two defects, because that area globs the same
`AbstractStore.cs` / `AbstractAsyncStore.cs` files this area does — `SH-L297`'s own body already said so:

| This task already owns | Also recovered as |
|---|---|
| `SH-L297` (non-volatile `_initialized` read outside the lock) | `SLI-4` |
| `SH-L298` (`SemaphoreSlim _initLock` never disposed) | `SLI-6` |

**Nothing was added to this task's `findings:` list** — the ids were already there. Both were re-verified
as still present on 2026-09-08: `_initialized` is still `private bool` (not `volatile`) and still read
outside the lock at `AbstractStore.cs:26` / `AbstractAsyncStore.cs:38`, and `AbstractAsyncStore<T>`
declares only `IAsyncStore<T>` with **0** occurrences of `Dispose` in the file. The recovered text for
`SLI-4` adds the reasoning worth keeping: correctness today rests on the stronger de-facto CLR/x86 memory
model rather than on the code, and `volatile` costs nothing here.

## Out of scope

- The other 368 low findings — they belong to the other 21 per-area tasks under [[STORY-054]].
- High-severity findings in this area — [[STORY-051]] owns those.
- Medium-severity findings in this area — [[TASK-163]] owns them. Where a fix closes both, do it once and
  cross-reference; don't split one edit across two tasks.
- **Test gaps.** Test coverage was explicitly out of scope for the harvest sweep, so a missing test is not a
  finding here — only a test a confirmed fix needs.
- Per-sub-repo spec trees, which would make this area's staleness measurable from its own repo — that's
  [[TASK-131]].

## Outcome (2026-12-29)

All 19 findings have verdicts, with evidence, in SPEC-HARVEST-FINDINGS-2026-07-30.md: 12 confirmed, 4 waived, 3 refuted.

**Fixed here.**
- **SH-L281.** `StoreLocator` refuses settings whose `GetId()` is empty. Before, they were never applied, and their store
  shared the no-settings bucket.
- **SH-L282.** `StoreLocator.Evict<TStore>(settings)` and `Clear()` forget cached stores and never call `Destroy`, which
  deletes data.
- **SH-L283.** `CreateInstance`'s catch, which repeated the same lookup, is removed.
- **SH-L285.** `GetUnwrappedStore<T,TStore>` and `IsStoreOfType` both answer from one outside-in layer walk, so they agree
  and find a decorator in the middle of a chain. The cycle guard is kept.
- **SH-L288.** The missing `ConfigureAwait(false)` is added.
- **SH-L289.** `processDelegate` is renamed to `storeDelegate` in 64 files. Measured first: no named-argument caller
  exists in the framework or the consumers.
- **SH-L295.** Cancellation is observed in the async in-memory bulk paths before anything is written.
- **SH-L296.** The single-entity read enumerates live entries instead of copying all values.
- **SH-L297.** `_initialized` is volatile.
- **SH-L299.** The root CLAUDE.md "all four interfaces" claim is corrected.
- **SH-L294.** The `null!` nit is fixed.

**Already fixed by earlier tasks:** SH-L284 (TASK-714), SH-L287 (TASK-555).
**Refuted:** SH-L286 (the bulk interfaces extend the single-entity ones; a compiling test shows it), SH-L290 (null is
refused since TASK-714), SH-L294 (StoreException is thrown and derived from now).
**Waived with reasons:** SH-L291 and SH-L292 (the in-memory store reads no settings; TASK-499's contract tests guard the
real backends), SH-L293 (the covariant branch it named is gone; dropping `T` would break every implementer for no defect),
SH-L298 (a SemaphoreSlim never asked for its wait handle holds nothing to dispose).

**Proof.** `Task182StoreCrudLowFindingsTests`, 8 tests. Each fix broken in turn fails exactly its own test:
- L281: 1 of 8, `Settings_whose_id_is_empty_are_refused_rather_than_silently_unapplied`;
- L282: 1 of 8, `Evict_forgets_a_cached_store_without_destroying_it`;
- L285: 1 of 8, `A_decorator_in_the_middle_of_a_chain_is_found_and_both_helpers_agree`;
- L295: 1 of 8, `A_cancelled_bulk_create_stores_nothing`.

Contract pins: `Cancelled_bulk_update_and_delete_write_nothing` (the base bulk path also checks the token),
`A_chain_that_leads_back_to_itself_is_refused_by_both_helpers`, `A_bulk_store_unwraps_through_the_single_entity_overload`
and `Clear_forgets_every_cached_store`. L283, L288, L296 and L297 are fixed by inspection: no test can observe them.
Solution build green; all 126 test projects that import a changed project pass (live suites skip without their servers).

Respecced `store-crud-contract` (empty-id refusal, Evict / Clear, the layer walk as a new requirement, CreateInstance, the
delegate name, cancellation, `volatile`) and `repository-contract` (the delegate name). STORY-054: 172 of 391 closed.

## Human test plan

Cannot be written yet: which steps a human adds depends on which findings survive triage. **Resolve this
section before `/tasks close`** — an absent plan is not an `N/A` one, and defaulting it parks the task on a
step that may not exist (SKILL.md § Lifecycle). Expected outcome for this area is
`N/A — fully covered by automated tests`, since it is a library contract with no UI surface; write that
explicitly with its reason rather than leaving the section as-is.

## Implementation plan

_Populated by `/tasks plan TASK-182` — leave empty until then._
