---
id: TASK-181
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
findings: [SH-L328, SH-L329, SH-L330, SH-L331, SH-L332, SH-L333, SH-L334, SH-L335, SH-L336, SH-L337, SH-L338, SH-L339, SH-L340, SH-L341, SH-L342, SH-L343, SH-L344, SH-L345, SH-L346]
pr: null
github-issue: null
jira-key: null
---

# Triage the 19 low spec-harvest findings in `validation-and-rules`

## Context

Filed by `/tasks intake --epic EPIC-014` on 2026-08-09, decomposing [[STORY-054]] — which held all
387 low findings as an unscheduled checklist. A checklist line is
filed, not scheduled: only `status: todo` **tasks** are ranked by `/tasks pick`, by the `Next up` snapshot,
or by [[fix-next]], so the whole backlog was invisible to every picker. This task owns the **19** findings
that fall in the `validation-and-rules` area.

**Findings:** `SH-L328`–`SH-L346` (contiguous), detailed in
[`SPEC-HARVEST-FINDINGS-2026-07-30.md`](../SPEC-HARVEST-FINDINGS-2026-07-30.md) § Low severity →
`### area: validation-and-rules`, lines 5024–5139.

**The contract under review** is specced in [`docs/specs/validation-and-rules.md`](../../../docs/specs/validation-and-rules.md), harvested from
2 source globs — `../Birko.Validation/**/*.cs`, `../Birko.Rules/**/*.cs`. Every one of
them points into a **sibling repo**, so a fix here normally lands as three commits in three repos (production,
regression suite, this file) per CLAUDE.md § Integration model.

**These are unverified harvester claims, not confirmed defects.** Confirm each against the code before fixing.
The prior to carry in comes from the only findings anyone has checked by hand: of 15 high findings verified at
harvest time, **12 held exactly and 3 needed their scope corrected**, 0 were outright refuted — so expect
roughly a quarter to be imprecise rather than wrong. Refuting on the record is a valid close; a finding
silently dropped is one the next sweep re-raises and someone re-litigates from scratch.

**Ordering constraint — the spec currently documents these defects as shipped behaviour.** The harvest specced
what the code *does*, defects included, which is exactly what let it find them. So a behavioural fix leaves
`docs/specs/validation-and-rules.md` lying until `/specs regen validation-and-rules` runs, and **that spec diff is the fix's evidence**.

## Acceptance criteria

- [x] All 19 findings are marked **confirmed**, **confirmed-narrower**, or **refuted** against the code,
      with the verdict and its evidence (`file:line` + the mechanism, not just the rule) written back into
      `SPEC-HARVEST-FINDINGS-2026-07-30.md`. Every `Verdict:` line names the specific code it traced
- [x] Confirmed findings are fixed with a regression test, or explicitly waived with a recorded reason.
      Findings sharing a root cause are fixed **together**, not one edit each
- [x] Each regression test is **red-verified**: reverting the fix fails it. Report the split as numbers, and
      name any test that passes either way as a contract pin rather than as evidence
- [x] Any behavioural fix is followed by `/specs regen validation-and-rules`, with the spec diff reviewed as the change's
      evidence
- [x] A confirmed finding too large for this task is spawned via `/tasks spawn` — never left as a ticked box
      with the work undone
- [x] [[STORY-054]]'s **Progress** line and `finding-count` reflect this area's closed count

## Out of scope

- The other 368 low findings — they belong to the other 21 per-area tasks under [[STORY-054]].
- High-severity findings in this area — [[STORY-051]] owns those.
- Medium-severity findings in this area — [[TASK-156]] owns them. Where a fix closes both, do it once and
  cross-reference; don't split one edit across two tasks.
- **Test gaps.** Test coverage was explicitly out of scope for the harvest sweep, so a missing test is not a
  finding here — only a test a confirmed fix needs.
- Per-sub-repo spec trees, which would make this area's staleness measurable from its own repo — that's
  [[TASK-131]].

## Outcome (2026-12-30)

All 19 findings have verdicts, with evidence, in SPEC-HARVEST-FINDINGS-2026-07-30.md: 17 fixed (SH-L334, L335, L344, L345
narrower), 1 refuted (SH-L332: `BuildIsNull` was rewritten and has no dead branch), 1 already fixed (SH-L336: groups
honour `IsNegated` since SH-H045).

**Birko.Rules.**
- **SH-L328:** an `IRule` that is neither a `Rule` nor a `RuleGroup` is refused by both engines. It answered `NoMatch`
  and compiled to `false`.
- **SH-L329:** the path caches keep only resolved paths.
- **SH-L330:** one case-insensitive lookup that prefers the exact case and the most derived declaration, and refuses
  ambiguity by name. It threw `AmbiguousMatchException`.
- **SH-L331:** a bool no longer names an enum member. `true` matched Monday.
- **SH-L333:** an Or group's match names the child that matched.
- **SH-L334, L335:** null guards; a null `ToString()` matches no string operator.
- **SH-L337:** README fixed.

**Birko.Validation.**
- **SH-L338:** tightened, not loosened. `EmailRule` checks a whitespace-only string, as `RegexRule` does.
- **SH-L339:** `CustomRule<T>` refuses an instance of another type. It passed, so the check never ran.
- **SH-L340:** `ValidateAsync` observes its token.
- **SH-L341:** `ValidateWithContext` and a context-aware `Must`, so `Items` and `DisplayName` can reach rules.
- **SH-L342:** a rule's own `PropertyName` is honoured.
- **SH-L343:** a matched group is a model-level error keyed by the empty string. It was keyed by its name or "Unknown".
- **SH-L344, L345:** null guards.
- **SH-L346:** README fixed.

Judgement calls:
- The context overload is `ValidateWithContext`, not a `Validate` overload. An overload made an existing
  `Validate(null)` call ambiguous, measured in the suite.
- For SH-L338, making `RegexRule` skip whitespace was rejected, because that would weaken a check.

**Proof.** `Task181RulesLowFindingsTests` (10) and `Task181ValidationLowFindingsTests` (7). Each fix broken in turn
fails its own test: L328 in each engine, L329 in each cache, L330 (2 tests), L331, L333, L334 for Rule and RuleSet, L335, L338, L339, L340 in each validator, L341, L342, L343, L344 for Merge and ValidationException. Two passed when their fix was broken: L335's first test never reached the ToString() path (a non-string member is refused earlier), so it was retargeted onto the rule's value and re-proved; L345's guard was already enforced by the base constructor with the same exception, so its test is a contract pin, not evidence (verdict narrowed). Two tests that pinned the old behaviour were inverted, not deleted (rule 56):
`Typed_IsValid_WhenContextHasWrongType` and `IsValid_WhitespaceString`.
Regression: all 96 suites importing Birko.Rules or Birko.Validation are green. One TASK-188 test built a field-less rule through the constructor, which now refuses null. It now sets the null through Field's public setter, which a rule read from data can still do, and keeps its purpose.

Respecced `validation-and-rules`: the ObjectRuleContext resolution and cache, enum conversion, group metadata and the
unsupported-rule refusal, ValidateAsync and the caller-built context, blank strings, CustomRule<T>, PropertyRule
filing, and RuleBasedValidator's group key. Scenarios that asserted the old behaviour were rewritten. STORY-054: 306 of
391 closed.

Not this task's: a CS8602 warning at `AbstractAsyncJsonStore.cs:479` is present in CI since before TASK-183 (21
occurrences on `4e16bdb9`).

**Follow-up after CI (2026-12-30).** CI on `aafdeca1` failed `An_unknown_field_is_not_cached`. It compared the size of the
process-wide path cache before and after, and parallel test classes add their own entries in between (rule 61). It now asks
for its own key, and confirms that a resolved path does appear. It still fails with either cache fix broken. Rules suite
1451 of 1451.

**Human test plan:** N/A — a library with no UI, fully covered by automated tests.

## Human test plan

Cannot be written yet: which steps a human adds depends on which findings survive triage. **Resolve this
section before `/tasks close`** — an absent plan is not an `N/A` one, and defaulting it parks the task on a
step that may not exist (SKILL.md § Lifecycle). Expected outcome for this area is
`N/A — fully covered by automated tests`, since it is a library contract with no UI surface; write that
explicitly with its reason rather than leaving the section as-is.

## Implementation plan

_Populated by `/tasks plan TASK-181` — leave empty until then._
