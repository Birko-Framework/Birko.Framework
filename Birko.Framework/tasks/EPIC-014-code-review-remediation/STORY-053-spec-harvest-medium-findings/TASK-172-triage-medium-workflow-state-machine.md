---
id: TASK-172
parent: STORY-053
feature: FEATURE-014
# status: todo | in-progress | review (code done, sign-off pending) | blocked | done | cancelled
status: done
priority: P2
assignee: ai
picked-by: fix-next
created: 2026-08-09
depends-on: []
blocks: []
# findings: ids this task remediates, from a review/audit/spec-harvest pass (CR-* SEC-* SH-* VC-*)
findings: [SH-M413, SH-M414, SH-M415, SH-M416, SH-M417, SH-M418, SH-M419, SH-M420, SH-M421]
pr: null
github-issue: null
jira-key: null
---

# Triage the 9 medium spec-harvest findings in `workflow-state-machine`

## Context

Filed by `/tasks intake --epic EPIC-014` on 2026-08-09, decomposing [[STORY-053]] — which held all
421 medium findings as an unscheduled checklist. A checklist line is
filed, not scheduled: only `status: todo` **tasks** are ranked by `/tasks pick`, by the `Next up` snapshot,
or by [[fix-next]], so the whole backlog was invisible to every picker. This task owns the **9** findings
that fall in the `workflow-state-machine` area.

**Findings:** `SH-M413`–`SH-M421` (contiguous), detailed in
[`SPEC-HARVEST-FINDINGS-2026-07-30.md`](../SPEC-HARVEST-FINDINGS-2026-07-30.md) § Medium severity →
`### area: workflow-state-machine`, lines 2966–3023.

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

- [x] All 9 findings are marked **confirmed**, **confirmed-narrower**, or **refuted** against the code,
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
- [x] [[STORY-053]]'s **Progress** line and `finding-count` reflect this area's closed count

## Out of scope

- The other 412 medium findings — they belong to the other 21 per-area tasks under [[STORY-053]].
- High-severity findings in this area — [[STORY-051]] owns those.
- Low-severity findings in this area — [[TASK-179]] owns them. Where a fix closes both, do it once and
  cross-reference; don't split one edit across two tasks.
- **Test gaps.** Test coverage was explicitly out of scope for the harvest sweep, so a missing test is not a
  finding here — only a test a confirmed fix needs.
- Per-sub-repo spec trees, which would make this area's staleness measurable from its own repo — that's
  [[TASK-131]].

## Human test plan

N/A — fully covered by automated tests: every finding is an engine, builder or store contract asserted by
Task172WorkflowFindingsTests and Task172SaveWroteNothingTests, with no UI surface.

## Implementation plan

_Populated by `/tasks plan TASK-172` — leave empty until then._

## Outcome

Of the 9 medium `workflow-state-machine` findings, 2 were stale: TASK-1032 replaced the seven per-backend stores with
one, which scopes by the workflow name it is given and materializes its queries (SH-M418, M420). The other 7 are fixed:
- **State-changed callback:** each subscriber is called on its own, after the transition; a throwing one neither faults
  it nor stops the others, and is recorded in `StateChangedSubscriberFailures` (SH-M413, rulebook #25). Subscribers
  registered through DI are separate, resolved at each notification.
- **Cancellation:** a cancelled transition is undone and the instance stays as it was (SH-M414, the user's decision).
- **User `WorkflowException`:** one raised by an action is rolled back like any failure (SH-M415).
- **Guarded alternatives:** the first transition whose guards pass fires (SH-M416, the user's decision).
- **Duplicate states:** a state declared twice is refused at `Build` (SH-M417).
- **Concurrent fires (SH-M419):** independent fires on one instance object are serialized, and the engine is
  run-to-completion. An action or subscriber advances the instance with the new `Raise`, which queues a trigger that runs
  after the current transition, inside the same `FireAsync` call; a direct `FireAsync` from inside the transition is
  refused. A failed transition discards what it raised; a raised trigger's outcome is reported in the new
  `TransitionResult.FollowUps` (`IsFailed` and `Error` for a failure) — the user's decisions. Each transition is announced
  exactly once, in history order. The cross-request race (two loads of one instance) is the store's: TASK-1093.
- **Empty save:** a save that wrote nothing throws (SH-M421).

Step 6: with the eight production files reverted to HEAD, 31 of the 33 new tests fail (those using APIs the old engine
lacks — `Raise`, `FollowUps`, `LockWaitTimeout`, `MaxFollowUps`, `StateChangedSubscriberFailures`, the subscriber-source
constructor — stubbed). The 2 that pass are contract pins of old behaviour this change keeps: a DI callback that depends
on the engine, and an argument error arriving in the returned Task.

How SH-M419 got here, for the next reader. The merge gate ran eight correctness passes. The first designs locked every
fire, then made the lock re-entrant for nested fires (an action or subscriber calling `FireAsync` on its own instance).
Each pass found new holes in nested fires under a lock: deadlocks, refusals that faulted the instance, notifications out
of order or announced twice, history out of order, rollbacks over committed nested work. Measured midway: no consumer
defines workflows that fire nested or concurrently, Symbio registers no subscriber, and `LoadAsync` returns a new object
per load. The user then chose run-to-completion: follow-up triggers are raised and queued, never fired inline, which
removes nested fires and the holes with them.

Tenth pass, 3 findings: an unawaited in-transition fire was refused silently into an unobserved Task (now refused at
the call); and two deadlocks the per-instance lock makes possible — two instances whose actions await fires of each
other, and an action awaiting a fire of its own instance from another thread. For those the user asked for the
documented industry practice: UML/SCXML run-to-completion and actor runtimes (Orleans, Akka) say send, don't wait, with a
call timeout as the safety net. Both are now in place: the rule is documented (README, spec), and the optional
`LockWaitTimeout` (off by default) turns such a deadlock into `WorkflowLockTimeoutException`.

Judgement calls: serialization is per instance object and per process, documented. A throwing subscriber's exception is
recorded, not rethrown, per rulebook #25. Side effects of actions already run are not undone by a rollback, so retried
actions must be idempotent (documented, the user's decision). The update branch of `SaveAsync` still trusts a void
`UpdateAsync`; a connectionless store's silent update is the store's own behaviour, outside this area.

## Progress log

- step 2 — picked; the last open task in STORY-053 (its 9 findings are the story's only open ones)
- step 3 — verified: hold — SH-M413, M414, M415, M416, M417, M419. Stale — SH-M418 and SH-M420: TASK-1032 replaced the seven per-backend stores with FactoryWorkflowInstanceStore, which scopes every query by the workflow name passed in (WorkflowInstanceOwnership refuses a save under another name) and materializes Find* (.ToList()). Narrower — SH-M421: the merged store returns whatever CreateAsync returns, and a store with no connector answers Guid.Empty. Decisions (the user's, 2026-12-15): SH-M414 a cancelled transition rolls back and stays Active, OperationCanceledException propagating as is; SH-M416 the first transition whose guards pass fires, Denied only when all deny with every reason; SH-M419 FireAsync is serialized per instance (refined after the merge gate's third pass: re-entrant — a fire from inside the running fire runs at once, independent callers wait)
- step 3b — not planned: one engine, one builder, one store; the decisions are the brief
- step 5 — fixes in WorkflowEngine (serialized fire, candidate fall-through, OCE rollback, filter removed, callback after commit), WorkflowInstance (FireLock, locked History), WorkflowBuilder (duplicate states), FactoryWorkflowInstanceStore (Guid.Empty refused); tests Task172WorkflowFindingsTests (7), Task172SaveWroteNothingTests (1); Workflow 55/55, Workflow.Stores 113/113 (the only importers)
- step 6 — reverted the four production files: 8/8 failed; no contract pins
- step 7 — respecced workflow-state-machine; requirements changed: duplicate states refused, first passing transition fires (Denied with every reason), permitted triggers follow, action failures incl. user WorkflowException rolled back and wrapped, cancellation undone, callback after the transition and cannot undo it, fires serialized per instance (new), save refuses Guid.Empty
- step 8 — handed to /tasks close --unattended; outcome in status:, commit in git log
- step 8 — merge gate, correctness pass 1: 5 findings; re-entrant fire refused (was a deadlock), notifications under the lock, subscribers isolated and failures recorded (rulebook #25), cancellation retry side effects documented as the user's decision, unsalted id hash is TASK-164's (follow-up commit); Workflow 57/57
- step 6 (final) — reverted the four production files: 10/10 failed (the subscriber-failure assertion stubbed for the old engine, which has no such member); no pins
- step 8 — merge gate, correctness pass 2: 2 findings, both fixed (notify after the fire lock in commit order via a notification lock; per-fire re-entry token instead of a leaking AsyncLocal flag); 2 guard tests; Workflow 59/59
- step 8 — merge gate, correctness pass 3: 4 findings; SH-M419 redecided by the user (re-entrant lock: nested fires from inside a fire run at once, independent callers wait), notification back under the lock with the fire's token, re-entry refusal and notification lock removed, DI callbacks separate subscribers; guard tests: action auto-advance, blocking subscriber, DI isolation; Workflow 60/60
- step 6 (final) — reverted the five production files: 9/13 failed; contract pins = the 4 nested-fire guards; Workflow 60/60, Workflow.Stores 113/113
- step 8 — merge gate, correctness pass 4: 3 findings, all fixed (subscriber source resolved per notification, nested fires registered and drained before release under one gate, this instance's WorkflowException from a subscriber rethrown); 3 guard tests; Workflow 63/63
- step 6 (final, after pass 4) — reverted the five production files: 10/16 failed; 6 contract pins (named in Outcome); Workflow 63/63
- step 8 — merge gate, correctness pass 5: 5 findings; measured consumers (none fire nested or concurrently; LoadAsync returns a new object per load) and the user chose a simple lock for independent callers with nested fires passing through; drain and rethrow removed; SH-M415 narrowed (this instance's own WorkflowException passes through); spawned TASK-1093 (optimistic concurrency on SaveAsync); Workflow 64/64
- step 6 (final, after pass 5) — reverted the five production files: 11/17 failed; 6 contract pins (named in Outcome); Workflow 64/64, Workflow.Stores 113/113
- step 8 — merge gate, correctness pass 6: 2 findings, both fixed (nested pass-through by identity; no rollback over a committed nested fire, outer record inserted at its start position); 2 guard tests; Workflow 66/66
- step 6 (final, after pass 6) — reverted the five production files: 14/19 failed; 5 contract pins; Workflow 66/66
- step 8 — merge gate, correctness pass 7: 3 findings, all fixed (record inserted at entry, announcements in history order with a gated hand-off to late nested fires, subscriber resolution failures recorded); 3 guard tests; Workflow 69/69
- step 6 (final, after pass 7) — reverted the five production files: 16/22 failed; 6 contract pins; Workflow 69/69
- step 3 (decision update, 2026-12-16) — SH-M419 redecided after eight merge-gate passes: run-to-completion. Actions and subscribers `Raise` follow-up triggers, which run after the current transition; a direct FireAsync from inside is refused; a failed transition discards what it raised; follow-up outcomes are reported in `FollowUps`
- step 8 — merge gate, correctness pass 8: 3 findings in nested-fire shapes; run-to-completion removes nested fires, so the double-announcement and stale-position findings go with them (pinned: each transition announced exactly once); Workflow 65/65
- step 6 (final, run-to-completion) — reverted the seven production files: 17/18 failed (5 stubbed: no Raise on the old engine); 1 contract pin; Workflow 65/65, Workflow.Stores 113/113; Symbio.Birko builds
- step 8 — merge gate, correctness pass 9: 4 findings; 3 fixed (a cancelled follow-up reported with the OperationCanceledException as Error, not faulted; Raise and draining share a lock, a late Raise refused; a guard's raise discarded on Denied/NotFound), 1 documented (a FireAsync from work an action started is refused while the transition runs; awaiting a foreign-flow fire deadlocks — inherent to run-to-completion); 4 guard tests; Workflow 69/69
- step 8 — merge gate, correctness pass 10: 3 findings; in-transition FireAsync refused at the call (not into the Task); the two lock deadlocks documented with the send-don't-wait rule and an optional LockWaitTimeout (the user's decision, after the documented practice: SCXML, Orleans, Akka); 3 guard tests; Workflow 72/72
- step 6 (final) — reverted the eight production files: 24/25 failed (tests of APIs the old engine lacks stubbed); 1 contract pin; Workflow 72/72, Workflow.Stores 113/113; Symbio.Birko builds
- step 8 — merge gate, correctness pass 11: 3 findings; a denied follow-up now drops what its guards raised (fixed, test); LockWaitTimeout default stays null (the user's decision: optional); awaiting a fire of the own instance from an action now faults it — the run-to-completion break, marked breaking in Recent Updates and the spec; Workflow 73/73
- step 8 — merge gate, correctness pass 12: 6 findings; 5 fixed (no follow-up starts after cancellation; a denied follow-up drops only its own raises, tagged by origin; IsFailed's cases documented; argument errors back in the Task; an invalid LockWaitTimeout refused when set), 1 decided (timeout default null, the user's decision); 3 guard tests; Workflow 76/76
- step 8 — merge gate, correctness pass 13: 3 findings; per-candidate raise origins (a denied alternative's raises dropped before the next is tried); MaxFollowUps cap (1000, validated) stops a raise cycle; the A->B->A chain through work the transition started is refused at once, not timed out — docs corrected to say so, the timeout covers cycles between independent callers; 2 guard tests; Workflow 78/78
- step 8 — merge gate, correctness pass 14: 2 findings; the fire closes under the queue lock on every exit (a late Raise refused, never dropped); detached work's timing-dependent FireAsync documented (inherent to flow-based "inside"; use Raise while the transition runs)
- step 8 — merge gate, correctness pass 15: 3 findings; StateChangedSubscriberFailures on IWorkflowEngine (rulebook #23; the claim that Symbio publishes state changes is wrong — it calls AddWorkflows() without it); a guard's Raise ignored while GetPermittedTriggers evaluates; timeout default null (the user's decision); 2 guard tests
- step 6 (final) — reverted the eight production files: 31/33 failed (new-API tests stubbed); 2 contract pins; Workflow 80/80, Workflow.Stores 113/113; Symbio.Birko builds
- step 8 — merge gate, correctness pass 16: 3 findings, all documentation or decided: an async-void subscriber that fires is documented as unsupported (subscribers are synchronous and Raise); IsFailed's guard-exception case documented (guards never fault); a cancellation after the commit reported in FollowUps (the user's decision), documented on FireAsync and in the README. The passes converged from code defects to wording; gate closed. Verdicts: correctness pass after 16 passes (every code finding fixed or decided, listed in this log); standards pass (solution and Symbio.Birko build, no nullable warnings in the change, Recent Updates 10.2 KB within budget); intent pass (9 findings verdicted, the user's decisions recorded, spec regenerated, STORY-053 at 428/428, TASK-1093 spawned); security pass (no secrets, no new external surface); comments pass
- step 8 — closed: status done
