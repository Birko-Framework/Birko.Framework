---
id: TASK-179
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
findings: [SH-L367, SH-L368, SH-L369, SH-L370, SH-L371, SH-L372, SH-L373, SH-L374, SH-L375, SH-L376, SH-L377, SH-L378, SH-L379, SH-L380, SH-L381, SH-L382, SH-L383, SH-L384, SH-L385, SH-L386, SH-L387]
pr: null
github-issue: null
jira-key: null
---

# Triage the 21 low spec-harvest findings in `workflow-state-machine`

## Context

Filed by `/tasks intake --epic EPIC-014` on 2026-08-09, decomposing [[STORY-054]] — which held all
387 low findings as an unscheduled checklist. A checklist line is
filed, not scheduled: only `status: todo` **tasks** are ranked by `/tasks pick`, by the `Next up` snapshot,
or by [[fix-next]], so the whole backlog was invisible to every picker. This task owns the **21** findings
that fall in the `workflow-state-machine` area.

**Findings:** `SH-L367`–`SH-L387` (contiguous), detailed in
[`SPEC-HARVEST-FINDINGS-2026-07-30.md`](../SPEC-HARVEST-FINDINGS-2026-07-30.md) § Low severity →
`### area: workflow-state-machine`, lines 5262–5388.

**The contract under review** is specced in [`docs/specs/workflow-state-machine.md`](../../../docs/specs/workflow-state-machine.md), harvested from
8 source globs — `../Birko.Workflow/**/*.cs`, `../Birko.Workflow.SQL/**/*.cs`, `../Birko.Workflow.ElasticSearch/**/*.cs`, and 5 more. Every one of
them points into a **sibling repo**, so a fix here normally lands as three commits in three repos (production,
regression suite, this file) per CLAUDE.md § Integration model.

**These are unverified harvester claims, not confirmed defects.** Confirm each against the code before fixing.
The prior to carry in comes from the only findings anyone has checked by hand: of 15 high findings verified at
harvest time, **12 held exactly and 3 needed their scope corrected**, 0 were outright refuted — so expect
roughly a quarter to be imprecise rather than wrong. Refuting on the record is a valid close; a finding
silently dropped is one the next sweep re-raises and someone re-litigates from scratch.

**Ordering constraint — the spec currently documents these defects as shipped behaviour.** The harvest specced
what the code *does*, defects included, which is exactly what let it find them. So a behavioural fix leaves
`docs/specs/workflow-state-machine.md` lying until `/specs regen workflow-state-machine` runs, and **that spec diff is the fix's evidence**.

## Acceptance criteria

- [x] All 21 findings are marked **confirmed**, **confirmed-narrower**, or **refuted** against the code,
      with the verdict and its evidence (`file:line` + the mechanism, not just the rule) written back into
      `SPEC-HARVEST-FINDINGS-2026-07-30.md`. Every `Verdict:` line names the specific code it traced
- [x] Confirmed findings are fixed with a regression test, or explicitly waived with a recorded reason.
      Findings sharing a root cause are fixed **together**, not one edit each
- [x] Each regression test is **red-verified**: reverting the fix fails it. Report the split as numbers, and
      name any test that passes either way as a contract pin rather than as evidence
- [x] Any behavioural fix is followed by `/specs regen workflow-state-machine`, with the spec diff reviewed as the change's
      evidence
- [x] A confirmed finding too large for this task is spawned via `/tasks spawn` — never left as a ticked box
      with the work undone
- [x] [[STORY-054]]'s **Progress** line and `finding-count` reflect this area's closed count

## Out of scope

- The other 366 low findings — they belong to the other 21 per-area tasks under [[STORY-054]].
- High-severity findings in this area — [[STORY-051]] owns those.
- Medium-severity findings in this area — [[TASK-172]] owns them. Where a fix closes both, do it once and
  cross-reference; don't split one edit across two tasks.
- **Test gaps.** Test coverage was explicitly out of scope for the harvest sweep, so a missing test is not a
  finding here — only a test a confirmed fix needs.
- Per-sub-repo spec trees, which would make this area's staleness measurable from its own repo — that's
  [[TASK-131]].

## Outcome (2026-12-30)

All 21 findings have verdicts, with evidence, in SPEC-HARVEST-FINDINGS-2026-07-30.md. Several had moved since the
harvest: the per-backend workflow packages were consolidated into `Birko.Workflow.Stores` (STORY-029).
- 15 fixed (SH-L370 and L376 narrower).
- 1 documented: SH-L379, scoped subscribers.
- 2 waived as design decisions: SH-L383 (an IDateTimeProvider dependency) and SH-L384 (indexes need a portable
  declaration or a SQL dependency).
- 1 already fixed: SH-L372, `History` is a snapshot.
- 2 obsolete: SH-L368 and L369; the Elasticsearch package was deleted.

**Engine.**
- **SH-L367:** a throwing guard is a new `WorkflowGuardException` naming the workflow, instance, state and trigger, and
  the instance is left as it was.
- **SH-L376:** a null definition or trigger is refused by name.
- **SH-L377:** a transition makes a `NotStarted` instance `Active`; it stayed `NotStarted` forever.

**Definition.**
- **SH-L373:** `Build()` copies the action and guard lists.
- **SH-L374:** `InitialState` refuses a blank name.
- **SH-L375:** builders refuse null delegates and reasons.
- **SH-L387:** a transition out of a final state is refused, since it could never fire.

**DI (SH-L378).** Each `AddWorkflowEngine` call replaces the earlier registrations, so one engine remains, the last
call's. A null `configure` is refused.
- `TryAdd` was rejected: it would silently drop an app's configured call made after a library default.

**Diagrams.**
- **SH-L380:** Mermaid uses generated state ids (`s0`, `s1`) labelled with the names, so no two states merge and any
  name renders.
- **SH-L381:** a blank description emits nothing.
- **SH-L382:** DOT escapes backslashes and line breaks.

**Model.**
- **SH-L370:** an empty history restores as none.
- **SH-L371:** an undefined status or an empty state is refused on restore.
- **SH-L385:** saving null data is refused by name.

**Interface (SH-L386).** `IWorkflowInstanceStore` declares `TData : class`.

**Proof.** `Task179WorkflowLowFindingsTests` (9) and `Task179WorkflowModelTests` (3). Each fix broken in turn fails its
own test: L367, L370, L371 (status and state), L373, L374, L375, L376, L377, L378, L380, L381, L382, L385, L387.
- L378's first test passed with the plain overload broken, because the configured call replaced everything after it.
  The test now also runs the other order and was re-proved.
- SH-L386 is compile-time.

Two older Mermaid tests asserted the name-as-id form and were updated to the ids.

Regression: Birko.Workflow.Tests 90 of 90, Birko.Workflow.Stores.Tests 184 of 184 (the two importers). The solution
builds, and the Birko.Sandbox consumer harness reports 0 failed. Symbio's only use is `AddWorkflowEngine`, unaffected.

Respecced `workflow-state-machine`. Two requirement titles were rewritten because they asserted the old behaviour: the
Mermaid identifiers, and the unchecked status cast.

**Human test plan:** N/A — a library with no UI, fully covered by automated tests. A rendered Mermaid diagram can be
checked in any Mermaid viewer, but the ids-with-labels form is standard `stateDiagram-v2`.

## Human test plan

Cannot be written yet: which steps a human adds depends on which findings survive triage. **Resolve this
section before `/tasks close`** — an absent plan is not an `N/A` one, and defaulting it parks the task on a
step that may not exist (SKILL.md § Lifecycle). Expected outcome for this area is
`N/A — fully covered by automated tests`, since it is a library contract with no UI surface; write that
explicitly with its reason rather than leaving the section as-is.

## Implementation plan

_Populated by `/tasks plan TASK-179` — leave empty until then._
