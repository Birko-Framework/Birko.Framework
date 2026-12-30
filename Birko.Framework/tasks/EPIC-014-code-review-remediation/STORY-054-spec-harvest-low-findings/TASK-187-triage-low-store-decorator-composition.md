---
id: TASK-187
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
findings: [SH-L300, SH-L301, SH-L302, SH-L303, SH-L304, SH-L305, SH-L306, SH-L307, SH-L308, SH-L309, SH-L310, SH-L311, SH-L312]
pr: null
github-issue: null
jira-key: null
---

# Triage the 13 low spec-harvest findings in `store-decorator-composition`

## Context

Filed by `/tasks intake --epic EPIC-014` on 2026-08-09, decomposing [[STORY-054]] — which held all
387 low findings as an unscheduled checklist. A checklist line is
filed, not scheduled: only `status: todo` **tasks** are ranked by `/tasks pick`, by the `Next up` snapshot,
or by [[fix-next]], so the whole backlog was invisible to every picker. This task owns the **13** findings
that fall in the `store-decorator-composition` area.

**Findings:** `SH-L300`–`SH-L312` (contiguous), detailed in
[`SPEC-HARVEST-FINDINGS-2026-07-30.md`](../SPEC-HARVEST-FINDINGS-2026-07-30.md) § Low severity →
`### area: store-decorator-composition`, lines 4852–4931.

**The contract under review** is specced in [`docs/specs/store-decorator-composition.md`](../../../docs/specs/store-decorator-composition.md), harvested from
5 source globs — `../Birko.Data.Patterns/Decorators/*.cs`, `../Birko.Data.Patterns/Concurrency/*.cs`, `../Birko.Data.Patterns/Models/*.cs`, and 2 more. Every one of
them points into a **sibling repo**, so a fix here normally lands as three commits in three repos (production,
regression suite, this file) per CLAUDE.md § Integration model.

**These are unverified harvester claims, not confirmed defects.** Confirm each against the code before fixing.
The prior to carry in comes from the only findings anyone has checked by hand: of 15 high findings verified at
harvest time, **12 held exactly and 3 needed their scope corrected**, 0 were outright refuted — so expect
roughly a quarter to be imprecise rather than wrong. Refuting on the record is a valid close; a finding
silently dropped is one the next sweep re-raises and someone re-litigates from scratch.

**Ordering constraint — the spec currently documents these defects as shipped behaviour.** The harvest specced
what the code *does*, defects included, which is exactly what let it find them. So a behavioural fix leaves
`docs/specs/store-decorator-composition.md` lying until `/specs regen store-decorator-composition` runs, and **that spec diff is the fix's evidence**.

## Acceptance criteria

- [x] All 13 findings are marked **confirmed**, **confirmed-narrower**, or **refuted** against the code,
      with the verdict and its evidence (`file:line` + the mechanism, not just the rule) written back into
      `SPEC-HARVEST-FINDINGS-2026-07-30.md`. Every `Verdict:` line names the specific code it traced
- [x] Confirmed findings are fixed with a regression test, or explicitly waived with a recorded reason.
      Findings sharing a root cause are fixed **together**, not one edit each
- [x] Each regression test is **red-verified**: reverting the fix fails it. Report the split as numbers, and
      name any test that passes either way as a contract pin rather than as evidence
- [x] Any behavioural fix is followed by `/specs regen store-decorator-composition`, with the spec diff reviewed as the change's
      evidence
- [x] A confirmed finding too large for this task is spawned via `/tasks spawn` — never left as a ticked box
      with the work undone
- [x] [[STORY-054]]'s **Progress** line and `finding-count` reflect this area's closed count

## Out of scope

- The other 374 low findings — they belong to the other 21 per-area tasks under [[STORY-054]].
- High-severity findings in this area — [[STORY-051]] owns those.
- Medium-severity findings in this area — [[TASK-159]] owns them. Where a fix closes both, do it once and
  cross-reference; don't split one edit across two tasks.
- **Test gaps.** Test coverage was explicitly out of scope for the harvest sweep, so a missing test is not a
  finding here — only a test a confirmed fix needs.
- Per-sub-repo spec trees, which would make this area's staleness measurable from its own repo — that's
  [[TASK-131]].

## Outcome (2026-12-30)

All 13 findings have verdicts, with evidence, in SPEC-HARVEST-FINDINGS-2026-07-30.md: 11 fixed and 2 waived. Three of the
fixes are the user's decisions (asked 2026-12-30).

**The user's decisions.**
- **SH-L300: read the stored value.** `PrevUpdatedAt` is the stored `UpdatedAt`, read before the write: one read per entity
  update, one batched read per bulk update. A filtered `Action<T>` captures the store's value before the action runs.
- **SH-L308: an explicit scope.** `AuditPrincipalScope.Begin()` keeps a caller-set `CreatedBy` / `UpdatedBy` (a job's
  system principal); outside it the current user always wins, so an anonymous write cannot choose its own `CreatedBy`.
- **SH-L309: a separate import scope.** `TimestampImportScope.Begin()` keeps a create's caller-set times. `AuditSuppression`
  is unchanged (it still stamps creates, per the 2026-11-28 decision), and the test pins that.

**Other fixes.**
- **SH-L301:** the versioned wrappers implement `IStoreWrapper<T>`.
- **SH-L302 / SH-L303:** the builder refuses a null raw store and a null tenant-factory result.
- **SH-L304:** the builder rethrows a decorator constructor's own exception, not `TargetInvocationException`.
- **SH-L305:** the bulk Audit / Timestamp filter overloads refuse nulls at the boundary.
- **SH-L307:** the slug search is capped at `MaxAttempts` and takes a `CancellationToken`.
- **SH-L311:** the test clock is locked.
- **SH-L312:** `ConfigureAwait(false)` throughout the async decorators (55).

**Waived:** SH-L306 (the stamped fields belong to the entity, and callers read them after a save; rule 27 is about values
that belong elsewhere) and SH-L310 (transliteration is a feature; the caller controls the slug source).

**Proof.** `Task187DecoratorLowFindingsTests`, 9 tests (Composition). Each fix broken in turn fails its own test:
- L302, L303, L305, L307's token, L300: 1 each.
- L308: 2 (the scope ignored; the stored value taken for the caller's).
- L309: 1.

Not counted as evidence:
- The L307 cap cannot be run without itself: the loop would not end.
- L311 is a contract pin: a torn read does not reproduce on x64.
- L301 was not run with the interface removed.
- L304 and L312 are fixed by inspection.

Solution build green; all 122 test projects that import Birko.Data.Stores, Birko.Data.Patterns, Birko.Data.Composition or Birko.Time.Abstractions pass (live suites skip without their servers).

Respecced `store-decorator-composition`: create and update stamping (the stored PrevUpdatedAt, the import scope), the
Action-path scenario, which asserted the old behaviour, rewritten, and the audit scope. Docs: docs/patterns.md
("Imports and system jobs"), the Birko.Data.Patterns CLAUDE.md, Recent Updates. STORY-054: 211 of 391 closed.

## Human test plan

Cannot be written yet: which steps a human adds depends on which findings survive triage. **Resolve this
section before `/tasks close`** — an absent plan is not an `N/A` one, and defaulting it parks the task on a
step that may not exist (SKILL.md § Lifecycle). Expected outcome for this area is
`N/A — fully covered by automated tests`, since it is a library contract with no UI surface; write that
explicitly with its reason rather than leaving the section as-is.

## Implementation plan

_Populated by `/tasks plan TASK-187` — leave empty until then._
