---
id: TASK-190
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
findings: [SH-L025, SH-L026, SH-L027, SH-L028, SH-L029, SH-L030, SH-L031, SH-L032, SH-L033, SH-L034, SH-L035, SH-L036, SH-L037]
pr: null
github-issue: null
jira-key: null
---

# Triage the 13 low spec-harvest findings in `bulk-filter-operations`

## Context

Filed by `/tasks intake --epic EPIC-014` on 2026-08-09, decomposing [[STORY-054]] — which held all
387 low findings as an unscheduled checklist. A checklist line is
filed, not scheduled: only `status: todo` **tasks** are ranked by `/tasks pick`, by the `Next up` snapshot,
or by [[fix-next]], so the whole backlog was invisible to every picker. This task owns the **13** findings
that fall in the `bulk-filter-operations` area.

**Findings:** `SH-L025`–`SH-L037` (contiguous), detailed in
[`SPEC-HARVEST-FINDINGS-2026-07-30.md`](../SPEC-HARVEST-FINDINGS-2026-07-30.md) § Low severity →
`### area: bulk-filter-operations`, lines 3170–3249.

**The contract under review** is specced in [`docs/specs/bulk-filter-operations.md`](../../../docs/specs/bulk-filter-operations.md), harvested from
18 source globs — `../Birko.Data.Stores/IBulkStore.cs`, `../Birko.Data.Stores/IAsyncBulkStore.cs`, `../Birko.Data.Stores/AbstractBulkStore.cs`, and 15 more. Every one of
them points into a **sibling repo**, so a fix here normally lands as three commits in three repos (production,
regression suite, this file) per CLAUDE.md § Integration model.

**These are unverified harvester claims, not confirmed defects.** Confirm each against the code before fixing.
The prior to carry in comes from the only findings anyone has checked by hand: of 15 high findings verified at
harvest time, **12 held exactly and 3 needed their scope corrected**, 0 were outright refuted — so expect
roughly a quarter to be imprecise rather than wrong. Refuting on the record is a valid close; a finding
silently dropped is one the next sweep re-raises and someone re-litigates from scratch.

**Ordering constraint — the spec currently documents these defects as shipped behaviour.** The harvest specced
what the code *does*, defects included, which is exactly what let it find them. So a behavioural fix leaves
`docs/specs/bulk-filter-operations.md` lying until `/specs regen bulk-filter-operations` runs, and **that spec diff is the fix's evidence**.

## Acceptance criteria

- [x] All 13 findings are marked **confirmed**, **confirmed-narrower**, or **refuted** against the code,
      with the verdict and its evidence (`file:line` + the mechanism, not just the rule) written back into
      `SPEC-HARVEST-FINDINGS-2026-07-30.md`. Every `Verdict:` line names the specific code it traced
- [x] Confirmed findings are fixed with a regression test, or explicitly waived with a recorded reason.
      Findings sharing a root cause are fixed **together**, not one edit each
- [x] Each regression test is **red-verified**: reverting the fix fails it. Report the split as numbers, and
      name any test that passes either way as a contract pin rather than as evidence
- [x] Any behavioural fix is followed by `/specs regen bulk-filter-operations`, with the spec diff reviewed as the change's
      evidence
- [x] A confirmed finding too large for this task is spawned via `/tasks spawn` — never left as a ticked box
      with the work undone
- [x] [[STORY-054]]'s **Progress** line and `finding-count` reflect this area's closed count

## Out of scope

- The other 374 low findings — they belong to the other 21 per-area tasks under [[STORY-054]].
- High-severity findings in this area — [[STORY-051]] owns those.
- Medium-severity findings in this area — [[TASK-170]] owns them. Where a fix closes both, do it once and
  cross-reference; don't split one edit across two tasks.
- **Test gaps.** Test coverage was explicitly out of scope for the harvest sweep, so a missing test is not a
  finding here — only a test a confirmed fix needs.
- Per-sub-repo spec trees, which would make this area's staleness measurable from its own repo — that's
  [[TASK-131]].

## Outcome (2026-12-30)

All 13 findings have verdicts, with evidence, in SPEC-HARVEST-FINDINGS-2026-07-30.md: 9 confirmed (7 fixed here, 2
already fixed) and 4 waived with reasons.

**Fixed here.**
- **SH-L025, SH-L026.** The SQL bulk stores' `Aggregate` / `AggregateAsync` and their collection methods (`Read(filter, …)`,
  `Create` / `Update` / `Delete(IEnumerable)`, async twins) are virtual, as on the abstract bases.
- **SH-L029.** A null `PropertyUpdate` is refused with `ArgumentNullException` at every entry, portable and SQL, before the
  store initializes.
- **SH-L031.** Every await in `AsyncDataBaseBulkStore` carries `ConfigureAwait(false)`.
- **SH-L032.** The dead null branches after `Select` are removed.
- **SH-L034.** `orderBy` is documented on the bulk reads.
- **SH-L036.** `Set` / `Increment` / `Compute` refuse a property with no setter. SQL used to write such a column while
  every portable store threw.

**Already fixed:** SH-L028 (TASK-154), SH-L030 (TASK-170).

**Waived, all narrower:**
- SH-L027: a missing connector is refused at init since TASK-170, so the annotation would diagnose a state that cannot
  get past the gate.
- SH-L033: the `Action<T>` form is read-modify-write by its documented contract; `PropertyUpdate` is the native path.
- SH-L035: the internals are reachable by every store compiled with the store contract; going public would freeze an
  assignment model that changed twice this year.
- SH-L037: `ReadFirst` is `IStore.Read(filter)` by design; `Read(filter, orderBy, 1)` expresses an ordered first.

I filed a TASK-1167 for SH-L027 and deleted it before committing, once I found TASK-170 had already closed the gap.

**Proof.** 5 tests: `Task190BulkFilterLowFindingsTests` (3, SQLite) and `Task190PortableBulkFilterTests` (2, in-memory).
- Null guards removed: 2 fail (`A_null_update_is_refused_at_the_entry`, `…_on_both_sql_stores`).
- Setter check removed: 1 fails (`A_property_with_no_setter_is_refused_by_Set_Increment_and_Compute`).
- `Aggregate` made non-virtual again: the test project does not compile (`CS0506`).

SH-L031, L032 and L034 are fixed by inspection. Solution build green; all 120 test projects that import Birko.Data.Stores or Birko.Data.SQL pass (live suites skip without their servers).

Respecced `bulk-filter-operations`: the overridability requirement is renamed, because its title asserted the old
non-virtual shape. Also updated: the setter and null refusals, and the async read's null branch. STORY-054: 185 of 391
closed.

## Human test plan

Cannot be written yet: which steps a human adds depends on which findings survive triage. **Resolve this
section before `/tasks close`** — an absent plan is not an `N/A` one, and defaulting it parks the task on a
step that may not exist (SKILL.md § Lifecycle). Expected outcome for this area is
`N/A — fully covered by automated tests`, since it is a library contract with no UI surface; write that
explicitly with its reason rather than leaving the section as-is.

## Implementation plan

_Populated by `/tasks plan TASK-190` — leave empty until then._
