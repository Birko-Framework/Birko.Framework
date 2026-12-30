---
id: TASK-192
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
findings: [SH-L207, SH-L208, SH-L209, SH-L210, SH-L211, SH-L212, SH-L213, SH-L214, SH-L215, SH-L216]
pr: null
github-issue: null
jira-key: null
---

# Triage the 10 low spec-harvest findings in `schema-index-and-ddl`

## Context

Filed by `/tasks intake --epic EPIC-014` on 2026-08-09, decomposing [[STORY-054]] — which held all
387 low findings as an unscheduled checklist. A checklist line is
filed, not scheduled: only `status: todo` **tasks** are ranked by `/tasks pick`, by the `Next up` snapshot,
or by [[fix-next]], so the whole backlog was invisible to every picker. This task owns the **10** findings
that fall in the `schema-index-and-ddl` area.

**Findings:** `SH-L207`–`SH-L216` (contiguous), detailed in
[`SPEC-HARVEST-FINDINGS-2026-07-30.md`](../SPEC-HARVEST-FINDINGS-2026-07-30.md) § Low severity →
`### area: schema-index-and-ddl`, lines 4282–4343.

**The contract under review** is specced in [`docs/specs/schema-index-and-ddl.md`](../../../docs/specs/schema-index-and-ddl.md), harvested from
16 source globs — `../Birko.Data.Patterns/Schema/*.cs`, `../Birko.Data.Patterns/IndexManagement/*.cs`, `../Birko.Data.SQL/Attributes/*.cs`, and 13 more. Every one of
them points into a **sibling repo**, so a fix here normally lands as three commits in three repos (production,
regression suite, this file) per CLAUDE.md § Integration model.

**These are unverified harvester claims, not confirmed defects.** Confirm each against the code before fixing.
The prior to carry in comes from the only findings anyone has checked by hand: of 15 high findings verified at
harvest time, **12 held exactly and 3 needed their scope corrected**, 0 were outright refuted — so expect
roughly a quarter to be imprecise rather than wrong. Refuting on the record is a valid close; a finding
silently dropped is one the next sweep re-raises and someone re-litigates from scratch.

**Ordering constraint — the spec currently documents these defects as shipped behaviour.** The harvest specced
what the code *does*, defects included, which is exactly what let it find them. So a behavioural fix leaves
`docs/specs/schema-index-and-ddl.md` lying until `/specs regen schema-index-and-ddl` runs, and **that spec diff is the fix's evidence**.

## Acceptance criteria

- [x] All 10 findings are marked **confirmed**, **confirmed-narrower**, or **refuted** against the code,
      with the verdict and its evidence (`file:line` + the mechanism, not just the rule) written back into
      `SPEC-HARVEST-FINDINGS-2026-07-30.md`. Every `Verdict:` line names the specific code it traced
- [x] Confirmed findings are fixed with a regression test, or explicitly waived with a recorded reason.
      Findings sharing a root cause are fixed **together**, not one edit each
- [x] Each regression test is **red-verified**: reverting the fix fails it. Report the split as numbers, and
      name any test that passes either way as a contract pin rather than as evidence
- [x] Any behavioural fix is followed by `/specs regen schema-index-and-ddl`, with the spec diff reviewed as the change's
      evidence
- [x] A confirmed finding too large for this task is spawned via `/tasks spawn` — never left as a ticked box
      with the work undone
- [x] [[STORY-054]]'s **Progress** line and `finding-count` reflect this area's closed count

## Out of scope

- The other 377 low findings — they belong to the other 21 per-area tasks under [[STORY-054]].
- High-severity findings in this area — [[STORY-051]] owns those.
- Medium-severity findings in this area — [[TASK-154]] owns them. Where a fix closes both, do it once and
  cross-reference; don't split one edit across two tasks.
- **Test gaps.** Test coverage was explicitly out of scope for the harvest sweep, so a missing test is not a
  finding here — only a test a confirmed fix needs.
- Per-sub-repo spec trees, which would make this area's staleness measurable from its own repo — that's
  [[TASK-131]].

## Outcome (2026-12-30)

All 10 findings have verdicts, with evidence, in SPEC-HARVEST-FINDINGS-2026-07-30.md: 6 fixed, 1 already fixed, 1 waived,
1 refuted by measurement and 1 spawned.

**Fixed.**
- **SH-L207:** a bare `[MaxLengthField]` (0) no longer cancels `[MaxLength]` / `[StringLength]`.
- **SH-L208:** one index name declared by both `[IndexedField]` and `[CompositeIndex]` fails table load naming it.
- **SH-L209:** Elasticsearch sizes in tb and pb parse.
- **SH-L210:** two properties on one column fail table load naming both.
- **SH-L211 (narrower):** a base-model property with no database-model counterpart is refused by name.
- **SH-L216:** a text, geo or hashed index field is refused by name (SQL: all non-standard; Elasticsearch: geo and
  hashed), never built as a plain index; `IndexField.Geo2d` added.

**Already fixed:** SH-L214 (SQLite lists real index columns).
**Waived:** SH-L212 (null SQL values are legitimate; the public dictionary type stays).
**Refuted, measured:** SH-L213. A field from `GetField` carries its table; a first guard was reverted as unreachable.
**Spawned:** SH-L215 → [[TASK-1171]] (index DDL on its own connection; joining the caller's transaction needs design, and
MySQL commits DDL implicitly).

**Proof.** 12 tests: `Task192SchemaLowFindingsTests` (5, SQLite) and `Task192IndexManagementTests` (7, Elasticsearch, no
server needed). Each fix broken in turn fails its own test:
- L207, L208, L210, SQL L216: 1 each;
- L209: 2 (tb, pb);
- Elasticsearch L216: 3 (Geo2d, Geo2dSphere, Hashed).

Contract pins: the SH-L213 test and the gb / b size cases. L211 is fixed by inspection.

**Consumers.** A scan of every repository under C:\Source found no model that declares an index both ways or maps two
properties to one column, so the two new refusals break no consumer.

`ParseSizeToBytes` is now `internal`, for the test.

Solution build green; all 90 test projects that import Birko.Data.SQL, Birko.Data.ElasticSearch or Birko.Data.Patterns pass (live suites skip without their servers).

Respecced `schema-index-and-ddl`: max length, composite discovery (the clash), table load (the column clash), the
Elasticsearch size units, the field factories and the field-type refusal. STORY-054: 244 of 391 closed.

## Human test plan

Cannot be written yet: which steps a human adds depends on which findings survive triage. **Resolve this
section before `/tasks close`** — an absent plan is not an `N/A` one, and defaulting it parks the task on a
step that may not exist (SKILL.md § Lifecycle). Expected outcome for this area is
`N/A — fully covered by automated tests`, since it is a library contract with no UI surface; write that
explicitly with its reason rather than leaving the section as-is.

## Implementation plan

_Populated by `/tasks plan TASK-192` — leave empty until then._
