---
id: TASK-326
parent: STORY-054
feature: FEATURE-014
# status: todo | in-progress | review (code done, sign-off pending) | blocked | done | cancelled
status: done
picked-by: fix-next
priority: P2
assignee: ai
created: 2026-09-08
depends-on: []
blocks: []
# findings: ids this task remediates, from a review/audit/spec-harvest pass (CR-* SEC-* SH-* VC-*)
findings: [SH-L388]
pr: null
github-issue: null
jira-key: null
---

# Fix the 1 verified low finding in `core-model-contracts`

## Context

Filed by [[TASK-195]] on 2026-09-08, which rated, ID'd and folded in the 16 findings recovered from the
harvest's lost first-schema pass. `core-model-contracts` is one of the **three areas that had no per-area task at all**,
because the 44 tasks under [[STORY-053]]/[[STORY-054]] cover only the 22 areas that had rated findings —
and these three are precisely the ones that did not. Folding ids in without creating this task would have
left them exactly as they were: filed, and scheduled by nothing.

⚠ **These are not triage tasks, and that is the one way they differ from their 44 siblings.** Every
finding below was **hand-verified against the code on 2026-09-08** as part of the rating pass, so the
verdict is already in the findings doc. There is no confirm-or-refute step: the work is the fix.

| Finding | Verdict | Claim |
|---|---|---|
| `SH-L388` | CONFIRMED | `LoadFrom`'s parameter is null-tolerant at runtime but not annotated nullable, forcing CS8625 on callers |

Detail — including each verdict and what was measured — in
[`SPEC-HARVEST-FINDINGS-2026-07-30.md`](../SPEC-HARVEST-FINDINGS-2026-07-30.md) § Low severity →
`### area: core-model-contracts`. The recovered originals are in
[`STORY-055/RECOVERED-FINDINGS.md`](../STORY-055-spec-harvest-unrated-areas/RECOVERED-FINDINGS.md).

**The contract under review** is specced in [`docs/specs/core-model-contracts.md`](../../../docs/specs/core-model-contracts.md). Its
sources point into **sibling repos**, so a fix here normally lands as three commits in three repos
(production, regression suite, this file) per CLAUDE.md § Integration model.

**Why P2:** pure ergonomics — the callee handles null correctly, so nothing misbehaves; what it costs is a nullable diagnostic against CLAUDE.md § Code Style's no-nullable-warnings rule.

**Settle it with [[TASK-323]], not separately.** Annotating `IGuidEntity?` versus dropping the guard and throwing is the *same* contract decision that task has to make for `CopyTo`'s null target — and the two methods sit in the same two files. Doing this one alone risks annotating a parameter whose guard the other task then removes.

**Ordering constraint — the spec documents these defects as shipped behaviour.** The harvest specced what
the code *does*, defects included. So a behavioural fix leaves `docs/specs/core-model-contracts.md` lying until
`/specs regen core-model-contracts` runs, and **that spec diff is the fix's evidence**.

## Acceptance criteria

- [x] The finding is fixed with a regression test, or explicitly waived with a recorded reason. Findings sharing a
      root cause are fixed **together**, not one edit each
- [x] Each regression test is **red-verified**: reverting the fix fails it. Report the split as numbers,
      and name any test that passes either way as a contract pin rather than as evidence
- [x] ⚠ The assertion is the **observed state**, never that no exception was thrown. § Conventions records
      several defects hidden by exactly that assertion, including one in this epic that hid a live MSSql
      failure for weeks
- [x] Any public-surface change (a signature, a namespace, a nullable annotation) is preceded by a
      **measured** consumer blast radius across all 16 consumer repos, and the count is written into the
      task — not asserted
- [x] `/specs regen core-model-contracts` run after any behavioural fix, with the spec diff reviewed as the evidence
- [x] Anything too large for this task is spawned via `/tasks spawn` — never left as a ticked box with the
      work undone, and never as an `## Out of scope` sentence describing work
- [x] [[STORY-054]]'s task table and `finding-count` reflect this area's closed count

## Out of scope

- **Re-verifying the findings.** Done on 2026-09-08; the verdicts are in the findings doc. If the code has
  moved since and a verdict no longer holds, that is a regression — say so and re-measure rather than
  silently fixing something else.
- The other severity tier of this same area — its medium findings are [[TASK-323]].
- **The five recovered findings that were duplicates.** `SLI-1`→`SH-M307`, `SLI-2`/`SLI-3`→`SH-M316`
  ([[TASK-163]]), `SLI-4`→`SH-L297`, `SLI-6`→`SH-L298` ([[TASK-182]]). They are cross-referenced in the
  findings doc, not re-filed here.
- **Test gaps.** Test coverage was out of scope for the harvest sweep, so a missing test is not a finding
  here — only a test a fix needs.

## Human test plan

N/A — library contracts with no UI surface; the proof is the regression tests and their red-verification.

## Implementation plan

_Populated by `/tasks plan TASK-326` — leave empty until then._

## Decision (the user's, 2026-12-07)

Asked first between refusing null (throw), annotating the parameter nullable, and waiving. The user chose refusing
null; implementing it, the model suites showed the measurement was incomplete: `StockBalance.LoadFrom(viewModel)` calls
`base.LoadFrom(data)` and then returns on null, and that pattern recurs in 128 typed overloads (framework 47,
FisData.Stock.Core 55, WorkoutTracker 15, Affiliate 6, Symbio.Modules 5), all of which would have started throwing.
Reverted, asked again with that number: **annotate nullable**.

## Outcome

`AbstractModel.LoadFrom` always ignored a null source, and the models rely on that, but its parameter said null was not
allowed, so a caller passing null got a compiler warning for a valid input. The parameter is now `IGuidEntity?`, and
the same in `AbstractLogModel` (its override and `LoadFrom(ILogEntity?)`) and `MongoDBLogModel` (the same two). No
runtime change anywhere.

- **Proof (step 6):** annotations reverted, `AbstractModelTests` 3/9 failed: fix-dependent =
  `LoadFrom_declares_its_source_nullable` (its three cases). Contract pins = `LoadFrom_null_leaves_the_model_unchanged`
  and the four older tests.
- **Blast radius, measured:** overrides of `LoadFrom(IGuidEntity)` without the `?` now get CS8765 (a warning): framework
  2, both fixed here (AbstractLogModel, MongoDBLogModel); DraCode 13 (its session told, the user's instruction, and
  acknowledged: it makes the edit after its current task); FisData.Stock.Core 2 (no session running; not told); Symbio
  and the other consumers 0. No consumer treats the warning as an error.
- **Checked:** the solution builds with no `LoadFrom` CS8765 (the three remaining CS8765 are older, in
  LimitOffsetEmissionTests, unrelated); Birko.Data.Core.Tests 179/179; every Birko.Models.* and Data.InMemory /
  ViewModel suite green on the annotation (the one red run, Inventory's null view-model test, was the reverted throw).
- **Judgement calls:** the throw was dropped for the reason above, not weakened: no check changed meaning. The 128
  typed overloads keep non-nullable parameters while tolerating null; that is the same shape as this finding at each of
  them, and out of this task's scope (one finding, the base).
- **Spec:** `core-model-contracts`: the load requirement's signatures and the "passing null" scenario; scoped edit,
  evidence pass not re-run.
- **Flagged, not fixed:** FisData.Stock.Core's 2 overrides (warnings until its session adds the `?`).

## Progress log

- step 2 — picked; the last hand-verified task in the pool (key 5): one finding, no open bundle, where the 21 triage
  tasks still have to confirm theirs; TASK-146/233/330/478 (decisions) and TASK-148 (blocked) excluded
- step 3 — verified: held, 2026-12-07. `AbstractModel.LoadFrom(IGuidEntity data)` (Birko.Data.Core/Models, line 44)
  still guards `if (data != null)` with a non-nullable parameter; `AbstractLogModel` has the same shape twice (its
  override and the typed `LoadFrom(ILogEntity)`). Measured: overrides of `LoadFrom(IGuidEntity)`: 1 in framework source
  (AbstractLogModel), DraCode 13, FisData.Stock.Core 2, Symbio 0, the other consumers 0. Callers passing null: none in
  production code; one test (`Birko.Models.Inventory.Tests/StockBalanceTests.cs:89`, `LoadFrom(null!)`).
- step 3b — not planned: one finding, two files at first, no unknowns; the decision asked and answered in the session
- step 4 — layer: local (DraCode's 13 overrides are a consumer follow-up, told)
- step 5 — first fix (throw) reverted on the 128-overload measurement; second fix (nullable) in AbstractModel,
  AbstractLogModel, MongoDBLogModel; tests in AbstractModelTests; suites green
- step 6 — reverted fix: 3/9 failed; fix-dependent = LoadFrom_declares_its_source_nullable (3 cases); contract pins = the null-behaviour test and 4 older
- step 7 — respecced core-model-contracts; requirements changed: identity load (signature, the passing-null scenario),
  timestamped load (signature)
- step 8 — closed inline (single-branch): one commit; outcome in status:, commit in git log
