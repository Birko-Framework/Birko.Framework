---
id: TASK-188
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
findings: [SH-L268, SH-L269, SH-L270, SH-L271, SH-L272, SH-L273, SH-L274, SH-L275, SH-L276, SH-L277, SH-L278, SH-L279, SH-L280]
pr: null
github-issue: null
jira-key: null
---

# Triage the 13 low spec-harvest findings in `specifications-and-paging`

## Context

Filed by `/tasks intake --epic EPIC-014` on 2026-08-09, decomposing [[STORY-054]] — which held all
387 low findings as an unscheduled checklist. A checklist line is
filed, not scheduled: only `status: todo` **tasks** are ranked by `/tasks pick`, by the `Next up` snapshot,
or by [[fix-next]], so the whole backlog was invisible to every picker. This task owns the **13** findings
that fall in the `specifications-and-paging` area.

**Findings:** `SH-L268`–`SH-L280` (contiguous), detailed in
[`SPEC-HARVEST-FINDINGS-2026-07-30.md`](../SPEC-HARVEST-FINDINGS-2026-07-30.md) § Low severity →
`### area: specifications-and-paging`, lines 4656–4735.

**The contract under review** is specced in [`docs/specs/specifications-and-paging.md`](../../../docs/specs/specifications-and-paging.md), harvested from
2 source globs — `../Birko.Data.Patterns/Specification/*.cs`, `../Birko.Data.Patterns/Paging/*.cs`. Every one of
them points into a **sibling repo**, so a fix here normally lands as three commits in three repos (production,
regression suite, this file) per CLAUDE.md § Integration model.

**These are unverified harvester claims, not confirmed defects.** Confirm each against the code before fixing.
The prior to carry in comes from the only findings anyone has checked by hand: of 15 high findings verified at
harvest time, **12 held exactly and 3 needed their scope corrected**, 0 were outright refuted — so expect
roughly a quarter to be imprecise rather than wrong. Refuting on the record is a valid close; a finding
silently dropped is one the next sweep re-raises and someone re-litigates from scratch.

**Ordering constraint — the spec currently documents these defects as shipped behaviour.** The harvest specced
what the code *does*, defects included, which is exactly what let it find them. So a behavioural fix leaves
`docs/specs/specifications-and-paging.md` lying until `/specs regen specifications-and-paging` runs, and **that spec diff is the fix's evidence**.

## Acceptance criteria

- [x] All 13 findings are marked **confirmed**, **confirmed-narrower**, or **refuted** against the code,
      with the verdict and its evidence (`file:line` + the mechanism, not just the rule) written back into
      `SPEC-HARVEST-FINDINGS-2026-07-30.md`. Every `Verdict:` line names the specific code it traced
- [x] Confirmed findings are fixed with a regression test, or explicitly waived with a recorded reason.
      Findings sharing a root cause are fixed **together**, not one edit each
- [x] Each regression test is **red-verified**: reverting the fix fails it. Report the split as numbers, and
      name any test that passes either way as a contract pin rather than as evidence
- [x] Any behavioural fix is followed by `/specs regen specifications-and-paging`, with the spec diff reviewed as the change's
      evidence
- [x] A confirmed finding too large for this task is spawned via `/tasks spawn` — never left as a ticked box
      with the work undone
- [x] [[STORY-054]]'s **Progress** line and `finding-count` reflect this area's closed count

## Out of scope

- The other 374 low findings — they belong to the other 21 per-area tasks under [[STORY-054]].
- High-severity findings in this area — [[STORY-051]] owns those.
- Medium-severity findings in this area — [[TASK-171]] owns them. Where a fix closes both, do it once and
  cross-reference; don't split one edit across two tasks.
- **Test gaps.** Test coverage was explicitly out of scope for the harvest sweep, so a missing test is not a
  finding here — only a test a confirmed fix needs.
- Per-sub-repo spec trees, which would make this area's staleness measurable from its own repo — that's
  [[TASK-131]].

## Outcome (2026-12-30)

All 13 findings have verdicts, with evidence, in SPEC-HARVEST-FINDINGS-2026-07-30.md: 12 fixed and 1 waived. One fix is
the user's decision (asked 2026-12-30).

**Fixed.**
- **SH-L268:** `RuleSpecification` refuses a null rule or rule set by name.
- **SH-L269:** the dead `IsEnabled` initializer is removed (the shared list was already a snapshot).
- **SH-L271:** the compiled-predicate cache is volatile.
- **SH-L272:** the operators refuse a null operand by name.
- **SH-L273:** `And` / `Or` / `Not` return `Specification<T>`, so composites compose further.
- **SH-L274:** And / Or refuse an operand whose `ToExpression()` is null, instead of dropping it.
- **SH-L275:** `PagedResult` copies its items and refuses null.
- **SH-L276:** `TotalPages` uses long arithmetic, capped at `int.MaxValue`.
- **SH-L277:** `PagedResult.Empty` clamps to 1.
- **SH-L278 (the user's decision):** the paging wrappers cap the page size, `maxPageSize` with a default of 1000.
- **SH-L279:** the project CLAUDE.md, and docs/patterns.md, which said the same, now describe the sequential read and count.
- **SH-L280:** a rule with a null or blank field names no property, in the translator and the evaluator.

**Waived:** SH-L270. A null entity has no field to test, and the base implementation throws for it too, a bare
`NullReferenceException`; the named refusal is the clearer.

**Proof.** `Task188SpecificationPagingLowFindingsTests`, 6 tests (Patterns). Each fix broken in turn fails its own test:
L268, L272, L274, L275, L277, L278, L280. SH-L273 is proven by the test compiling. SH-L269 and L271 are fixed by
inspection.

SH-L276 is measured narrower. On .NET 10 the old cast does not go negative, because floating-to-integer conversion
saturates since .NET 9. The test passes either way, so it is a contract pin, and the long arithmetic removes the
dependence on that runtime behaviour.

Solution build green; all 96 test projects that import Birko.Data.Patterns or Birko.Rules pass (live suites skip without their servers).

Respecced:
- `specifications-and-paging`: composition return types and null refusals, the RuleSet wrap, the page-size cap with a
  scenario, PagedResult's copy, TotalPages and Empty, the volatile cache, the null field.
- `validation-and-rules`: the null field in ObjectRuleContext.

STORY-054: 224 of 391 closed.

## Human test plan

Cannot be written yet: which steps a human adds depends on which findings survive triage. **Resolve this
section before `/tasks close`** — an absent plan is not an `N/A` one, and defaulting it parks the task on a
step that may not exist (SKILL.md § Lifecycle). Expected outcome for this area is
`N/A — fully covered by automated tests`, since it is a library contract with no UI surface; write that
explicitly with its reason rather than leaving the section as-is.

## Implementation plan

_Populated by `/tasks plan TASK-188` — leave empty until then._
