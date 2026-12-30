---
id: TASK-180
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
findings: [SH-L347, SH-L348, SH-L349, SH-L350, SH-L351, SH-L352, SH-L353, SH-L354, SH-L355, SH-L356, SH-L357, SH-L358, SH-L359, SH-L360, SH-L361, SH-L362, SH-L363, SH-L364, SH-L365, SH-L366]
pr: null
github-issue: null
jira-key: null
---

# Triage the 20 low spec-harvest findings in `views-and-aggregation`

## Context

Filed by `/tasks intake --epic EPIC-014` on 2026-08-09, decomposing [[STORY-054]] — which held all
387 low findings as an unscheduled checklist. A checklist line is
filed, not scheduled: only `status: todo` **tasks** are ranked by `/tasks pick`, by the `Next up` snapshot,
or by [[fix-next]], so the whole backlog was invisible to every picker. This task owns the **20** findings
that fall in the `views-and-aggregation` area.

**Findings:** `SH-L347`–`SH-L366` (contiguous), detailed in
[`SPEC-HARVEST-FINDINGS-2026-07-30.md`](../SPEC-HARVEST-FINDINGS-2026-07-30.md) § Low severity →
`### area: views-and-aggregation`, lines 5140–5261.

**The contract under review** is specced in [`docs/specs/views-and-aggregation.md`](../../../docs/specs/views-and-aggregation.md), harvested from
19 source globs — `../Birko.Data.Views/*.cs`, `../Birko.Data.Stores/Aggregate*.cs`, `../Birko.Data.Stores/IAggregatableStore.cs`, and 16 more. Every one of
them points into a **sibling repo**, so a fix here normally lands as three commits in three repos (production,
regression suite, this file) per CLAUDE.md § Integration model.

**These are unverified harvester claims, not confirmed defects.** Confirm each against the code before fixing.
The prior to carry in comes from the only findings anyone has checked by hand: of 15 high findings verified at
harvest time, **12 held exactly and 3 needed their scope corrected**, 0 were outright refuted — so expect
roughly a quarter to be imprecise rather than wrong. Refuting on the record is a valid close; a finding
silently dropped is one the next sweep re-raises and someone re-litigates from scratch.

**Ordering constraint — the spec currently documents these defects as shipped behaviour.** The harvest specced
what the code *does*, defects included, which is exactly what let it find them. So a behavioural fix leaves
`docs/specs/views-and-aggregation.md` lying until `/specs regen views-and-aggregation` runs, and **that spec diff is the fix's evidence**.

## Acceptance criteria

- [x] All 20 findings are marked **confirmed**, **confirmed-narrower**, or **refuted** against the code,
      with the verdict and its evidence (`file:line` + the mechanism, not just the rule) written back into
      `SPEC-HARVEST-FINDINGS-2026-07-30.md`. Every `Verdict:` line names the specific code it traced
- [x] Confirmed findings are fixed with a regression test, or explicitly waived with a recorded reason.
      Findings sharing a root cause are fixed **together**, not one edit each
- [x] Each regression test is **red-verified**: reverting the fix fails it. Report the split as numbers, and
      name any test that passes either way as a contract pin rather than as evidence
- [x] Any behavioural fix is followed by `/specs regen views-and-aggregation`, with the spec diff reviewed as the change's
      evidence
- [x] A confirmed finding too large for this task is spawned via `/tasks spawn` — never left as a ticked box
      with the work undone
- [x] [[STORY-054]]'s **Progress** line and `finding-count` reflect this area's closed count

## Out of scope

- The other 367 low findings — they belong to the other 21 per-area tasks under [[STORY-054]].
- High-severity findings in this area — [[STORY-051]] owns those.
- Medium-severity findings in this area — [[TASK-151]] owns them. Where a fix closes both, do it once and
  cross-reference; don't split one edit across two tasks.
- **Test gaps.** Test coverage was explicitly out of scope for the harvest sweep, so a missing test is not a
  finding here — only a test a confirmed fix needs.
- Per-sub-repo spec trees, which would make this area's staleness measurable from its own repo — that's
  [[TASK-131]].

## Outcome (2026-12-30)

All 20 findings have verdicts, with evidence, in SPEC-HARVEST-FINDINGS-2026-07-30.md:
- 17 fixed (SH-L350, L354, L359, L360 and L361 narrower).
- 2 already fixed: SH-L357 (positional aggregation names) and SH-L366 (`out string?`).
- 1 refuted by the user's decision: SH-L365. TASK-886 says an ungrouped aggregate answers one row even over no rows,
  on every provider.

**Paging, one answer on every view store.** `ViewPaging.Require` refuses a negative limit or offset by name on the
Elasticsearch, MongoDB, RavenDB, Cosmos DB and SQL view stores, and in `ApplyOrderingAndPaging`. A limit of 0 is no
rows everywhere. Before:
- MongoDB returned every document for a limit of 0;
- Elasticsearch sent `from: -5` to the server;
- an Elasticsearch page at or past `max_result_window` came back empty, read as the end of the data. It is now refused.

**Shared aggregation.**
- `GetBucketTime` is null when absent (SH-L347).
- `LinqAggregateAsync` observes its token (SH-L348).
- `TruncateToBucket` refuses a bucket of 0 or less (SH-L349).
- `ToSqlInterval` refuses text it cannot parse, through the parser's own `Refusal` (SH-L351, rule 34).
- `OrderBy.ToDictionary` keeps a repeated property's first direction (SH-L352).

**Views.**
- The registry is concurrent (SH-L353).
- A mapping with no public parameterless constructor is named (SH-L354).
- `Build()` refuses a view property written twice (SH-L364).
- MongoDB's `EnsureAsync` observes its token (SH-L359).
- RavenDB's unreachable fallbacks refuse rather than emit keys the map never projected (SH-L360, L361, rule 53).
- The SQL view store casts on both paths (SH-L362).
- `FunctionField.CreateFunctionField` refuses an unknown function at the producer (SH-L363).

**Proof.** Each fix broken in turn fails its own test: L347, L348, L349, L350, L351, L352, L354, L355, L356,
L358 (zero and negative), L359, L360, L361, L363, L364, and the SQL view store's paging wiring. Tests:
`Task180AggregateLowFindingsTests` (6), `Task180ViewsLowFindingsTests` (3), `Task180EsViewPagingTests` (2),
`Task180MongoViewPagingTests` (2), `Task180RavenTranslatorTests` (2), `Task180FunctionFieldTests` (1), plus one test in
`AggregateViewDdlTests`.

Not tested:
- SH-L353: a torn `Dictionary` cannot be produced on demand (rule 54).
- SH-L362: no row can be other than a `TView`.

The Elasticsearch and MongoDB tests run without a server: the refusals come before any request.
Full regression: 181 of 183 projects green. The other two are Avalonia's date-dependent datetime screenshot (TASK-1170, failing before this change) and ForeignAttributes, a helper library with no tests.

Respecced `views-and-aggregation`. Scenarios that asserted the old behaviour were rewritten:
- Mongo's ignored limit and offset;
- Elasticsearch's negative `from`;
- Raven's fallback key;
- the SQL store's async skip;
- `GetBucketTime`'s MinValue;
- `ToDictionary`'s last-wins;
- `ToSqlInterval`'s passthrough.

New scenarios: the registry, the builder and the window refusal. STORY-054: 326 of 391 closed.

**Human test plan:** N/A — a library with no UI, fully covered by automated tests.

## Human test plan

Cannot be written yet: which steps a human adds depends on which findings survive triage. **Resolve this
section before `/tasks close`** — an absent plan is not an `N/A` one, and defaulting it parks the task on a
step that may not exist (SKILL.md § Lifecycle). Expected outcome for this area is
`N/A — fully covered by automated tests`, since it is a library contract with no UI surface; write that
explicitly with its reason rather than leaving the section as-is.

## Implementation plan

_Populated by `/tasks plan TASK-180` — leave empty until then._
