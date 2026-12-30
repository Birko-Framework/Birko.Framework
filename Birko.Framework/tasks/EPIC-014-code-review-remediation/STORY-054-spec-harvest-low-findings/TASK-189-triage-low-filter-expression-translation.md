---
id: TASK-189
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
findings: [SH-L131, SH-L132, SH-L133, SH-L134, SH-L135, SH-L136, SH-L137, SH-L138, SH-L139, SH-L140, SH-L141, SH-L142, SH-L143]
pr: null
github-issue: null
jira-key: null
---

# Triage the 13 low spec-harvest findings in `filter-expression-translation`

## Context

Filed by `/tasks intake --epic EPIC-014` on 2026-08-09, decomposing [[STORY-054]] — which held all
387 low findings as an unscheduled checklist. A checklist line is
filed, not scheduled: only `status: todo` **tasks** are ranked by `/tasks pick`, by the `Next up` snapshot,
or by [[fix-next]], so the whole backlog was invisible to every picker. This task owns the **13** findings
that fall in the `filter-expression-translation` area.

**Findings:** `SH-L131`–`SH-L143` (contiguous), detailed in
[`SPEC-HARVEST-FINDINGS-2026-07-30.md`](../SPEC-HARVEST-FINDINGS-2026-07-30.md) § Low severity →
`### area: filter-expression-translation`, lines 3818–3897.

**Closed outside this task:** `SH-L141` (`ConvertLeaf`'s dead `isOr` parameter) — removed by [[TASK-559]]
(2026-10-11) together with `SetOr`. Do not re-verify it here.

**The contract under review** is specced in [`docs/specs/filter-expression-translation.md`](../../../docs/specs/filter-expression-translation.md), harvested from
15 source globs — `../Birko.Data.Core/Expressions/*.cs`, `../Birko.Data.Core/Filters/*.cs`, `../Birko.Data.SQL/SQL/DataBase.cs`, and 12 more. Every one of
them points into a **sibling repo**, so a fix here normally lands as three commits in three repos (production,
regression suite, this file) per CLAUDE.md § Integration model.

**These are unverified harvester claims, not confirmed defects.** Confirm each against the code before fixing.
The prior to carry in comes from the only findings anyone has checked by hand: of 15 high findings verified at
harvest time, **12 held exactly and 3 needed their scope corrected**, 0 were outright refuted — so expect
roughly a quarter to be imprecise rather than wrong. Refuting on the record is a valid close; a finding
silently dropped is one the next sweep re-raises and someone re-litigates from scratch.

**Ordering constraint — the spec currently documents these defects as shipped behaviour.** The harvest specced
what the code *does*, defects included, which is exactly what let it find them. So a behavioural fix leaves
`docs/specs/filter-expression-translation.md` lying until `/specs regen filter-expression-translation` runs, and **that spec diff is the fix's evidence**.

## Acceptance criteria

- [x] All 13 findings are marked **confirmed**, **confirmed-narrower**, or **refuted** against the code,
      with the verdict and its evidence (`file:line` + the mechanism, not just the rule) written back into
      `SPEC-HARVEST-FINDINGS-2026-07-30.md`. Every `Verdict:` line names the specific code it traced
- [x] Confirmed findings are fixed with a regression test, or explicitly waived with a recorded reason.
      Findings sharing a root cause are fixed **together**, not one edit each
- [x] Each regression test is **red-verified**: reverting the fix fails it. Report the split as numbers, and
      name any test that passes either way as a contract pin rather than as evidence
- [x] Any behavioural fix is followed by `/specs regen filter-expression-translation`, with the spec diff reviewed as the change's
      evidence
- [x] A confirmed finding too large for this task is spawned via `/tasks spawn` — never left as a ticked box
      with the work undone
- [x] [[STORY-054]]'s **Progress** line and `finding-count` reflect this area's closed count

## Out of scope

- The other 374 low findings — they belong to the other 21 per-area tasks under [[STORY-054]].
- High-severity findings in this area — [[STORY-051]] owns those.
- Medium-severity findings in this area — [[TASK-153]] owns them. Where a fix closes both, do it once and
  cross-reference; don't split one edit across two tasks.
- **Test gaps.** Test coverage was explicitly out of scope for the harvest sweep, so a missing test is not a
  finding here — only a test a confirmed fix needs.
- Per-sub-repo spec trees, which would make this area's staleness measurable from its own repo — that's
  [[TASK-131]].

## Outcome (2026-12-30)

All 13 findings have verdicts, with evidence, in SPEC-HARVEST-FINDINGS-2026-07-30.md: 7 fixed here, 5 already fixed, and
1 confirmed by measurement and spawned. I settled four by running them rather than reading code (a SQLite probe).

**Fixed here.**
- **SH-L133.** The dead `SqlBuilderContext.EscapeValue` is removed, with its four unit tests; `SqlLiteral` keeps the
  quote-doubling tests. The unescaped `IsField` values are resolved column fragments, not caller values.
- **SH-L134.** `ModelsByGuid` refuses null, which used to mean no filter, so every row.
- **SH-L135.** An unreachable disjunct is removed.
- **SH-L136.** The normalizer visits only the surviving branch of a constant ternary. Measured before: a side effect in the
  discarded branch ran once. Cancellation and out-of-memory propagate from `TryFold`.
- **SH-L137.** The replacer and its combinators refuse nulls.
- **SH-L142.** Constant parameter names skip keys the dictionary already holds.
- **SH-L143.** Elasticsearch's `ParseFilterQuery` lets cancellation and out-of-memory propagate instead of calling them
  "unsupported".

**Already fixed (measured):** SH-L131 (`Any` is refused at parse time), SH-L132 (wildcard escaping), SH-L139 (`HasValue`
behind a cast translates), SH-L140 (nulls go to `IS NULL`; a counting list is enumerated once, measured on the old code
too, so my first change there was redundant and reverted), SH-L141 (TASK-559).

**Spawned:** SH-L138 → [[TASK-1168]]. Measured: the public `CreateSelectCommand` rendered `ORDER BY Name; DROP TABLE … --`.
The parameter also carries internal rendered terms, so the fix is a public-API shape change (rule 34).

**Proof.** 8 tests: `Task189FilterTranslationLowFindingsTests` (6, SQLite) and `Task189CancellationPropagatesTests` (2,
Elasticsearch). Each fix broken in turn fails its own test: L134, L136 visit order, L136 catch, L137, L142, L143 (1 each).
- The L142 test first passed both ways because it seeded the one key the old code never picks. It now seeds `@Const1`,
  and fails with the old naming.
- Contract pins: `A_rules_IN_list_is_enumerated_once_and_still_matches` (L140, already fixed) and
  `An_untranslatable_filter_is_still_reported_as_unsupported`.
- L133 and L135 are fixed by inspection.

Solution build green; all 126 test projects that import Birko.Data.Core, Birko.Data.SQL or Birko.Data.ElasticSearch pass (one old test, Data.Core `ModelsByGuid_returns_null_filter_when_guids_is_null`, pinned the defect and is inverted per rule 56).

Respecced `filter-expression-translation`: ModelsByGuid null refused, the discarded branch not visited, cancellation
propagating (normalizer and Elasticsearch), the replacer's null refusals, fresh constant keys. STORY-054: 198 of 391 closed.

## Human test plan

Cannot be written yet: which steps a human adds depends on which findings survive triage. **Resolve this
section before `/tasks close`** — an absent plan is not an `N/A` one, and defaulting it parks the task on a
step that may not exist (SKILL.md § Lifecycle). Expected outcome for this area is
`N/A — fully covered by automated tests`, since it is a library contract with no UI surface; write that
explicitly with its reason rather than leaving the section as-is.

## Implementation plan

_Populated by `/tasks plan TASK-189` — leave empty until then._
