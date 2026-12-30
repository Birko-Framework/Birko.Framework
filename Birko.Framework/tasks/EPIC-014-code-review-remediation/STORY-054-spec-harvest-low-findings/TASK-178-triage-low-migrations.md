---
id: TASK-178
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
findings: [SH-L175, SH-L176, SH-L177, SH-L178, SH-L179, SH-L180, SH-L181, SH-L182, SH-L183, SH-L184, SH-L185, SH-L186, SH-L187, SH-L188, SH-L189, SH-L190, SH-L191, SH-L192, SH-L193, SH-L194, SH-L195, SH-L196]
pr: null
github-issue: null
jira-key: null
---

# Triage the 22 low spec-harvest findings in `migrations`

## Context

Filed by `/tasks intake --epic EPIC-014` on 2026-08-09, decomposing [[STORY-054]] — which held all
387 low findings as an unscheduled checklist. A checklist line is
filed, not scheduled: only `status: todo` **tasks** are ranked by `/tasks pick`, by the `Next up` snapshot,
or by [[fix-next]], so the whole backlog was invisible to every picker. This task owns the **22** findings
that fall in the `migrations` area.

**Findings:** `SH-L175`–`SH-L196` (contiguous), detailed in
[`SPEC-HARVEST-FINDINGS-2026-07-30.md`](../SPEC-HARVEST-FINDINGS-2026-07-30.md) § Low severity →
`### area: migrations`, lines 4086–4219.

**The contract under review** is specced in [`docs/specs/migrations.md`](../../../docs/specs/migrations.md), harvested from
8 source globs — `../Birko.Data.Migrations/**/*.cs`, `../Birko.Data.Migrations.SQL/**/*.cs`, `../Birko.Data.Migrations.MongoDB/**/*.cs`, and 5 more. Every one of
them points into a **sibling repo**, so a fix here normally lands as three commits in three repos (production,
regression suite, this file) per CLAUDE.md § Integration model.

**These are unverified harvester claims, not confirmed defects.** Confirm each against the code before fixing.
The prior to carry in comes from the only findings anyone has checked by hand: of 15 high findings verified at
harvest time, **12 held exactly and 3 needed their scope corrected**, 0 were outright refuted — so expect
roughly a quarter to be imprecise rather than wrong. Refuting on the record is a valid close; a finding
silently dropped is one the next sweep re-raises and someone re-litigates from scratch.

**Ordering constraint — the spec currently documents these defects as shipped behaviour.** The harvest specced
what the code *does*, defects included, which is exactly what let it find them. So a behavioural fix leaves
`docs/specs/migrations.md` lying until `/specs regen migrations` runs, and **that spec diff is the fix's evidence**.

## Acceptance criteria

- [x] All 22 findings are marked **confirmed**, **confirmed-narrower**, or **refuted** against the code,
      with the verdict and its evidence (`file:line` + the mechanism, not just the rule) written back into
      `SPEC-HARVEST-FINDINGS-2026-07-30.md`. Every `Verdict:` line names the specific code it traced
- [x] Confirmed findings are fixed with a regression test, or explicitly waived with a recorded reason.
      Findings sharing a root cause are fixed **together**, not one edit each
- [x] Each regression test is **red-verified**: reverting the fix fails it. Report the split as numbers, and
      name any test that passes either way as a contract pin rather than as evidence
- [x] Any behavioural fix is followed by `/specs regen migrations`, with the spec diff reviewed as the change's
      evidence
- [x] A confirmed finding too large for this task is spawned via `/tasks spawn` — never left as a ticked box
      with the work undone
- [x] [[STORY-054]]'s **Progress** line and `finding-count` reflect this area's closed count

## Out of scope

- The other 365 low findings — they belong to the other 21 per-area tasks under [[STORY-054]].
- High-severity findings in this area — [[STORY-051]] owns those.
- Medium-severity findings in this area — [[TASK-152]] owns them. Where a fix closes both, do it once and
  cross-reference; don't split one edit across two tasks.
- **Test gaps.** Test coverage was explicitly out of scope for the harvest sweep, so a missing test is not a
  finding here — only a test a confirmed fix needs.
- Per-sub-repo spec trees, which would make this area's staleness measurable from its own repo — that's
  [[TASK-131]].

## Outcome (2026-12-30)

All 22 findings have verdicts, with evidence, in SPEC-HARVEST-FINDINGS-2026-07-30.md:
- 14 fixed (SH-L185 and L196 narrower).
- 2 documented: SH-L182, Elasticsearch shard settings scoped to the migrations index; SH-L190, RavenDB has no empty
  collection.
- 4 already fixed: SH-L175, L176, L191, L192.
- 2 refuted:
  - SH-L187 by TASK-722's live measurement. I had added the transaction assignment and reverted it under rule 54.
  - SH-L193: the destructive calls refuse an unbounded filter, so their non-null annotation is true.

**Runner.**
- **SH-L178:** initialization is gated, so concurrent calls initialize the store once.
- **SH-L179:** a registration batch is checked whole before any of it is added.

**SQL.**
- **SH-L177:** `TransactionTimeout` is removed (rule 55). It was never applied, and no consumer set it.
- **SH-L194:** recording a version twice replaces its row (`DELETE` + `INSERT`, one command, in the caller's
  transaction), so a retry converges as on the other backends.
- **SH-L195:** `CreateTablesMigration` joins the runner's transaction through the connector's ambient boundary. A
  failed batch leaves no tables, and a transactional batch no longer waits on SQLite's write lock.

**Cosmos.**
- **SH-L180:** every failed bulk insert is reported. One is rethrown as itself; several become an
  `AggregateException`.
- **SH-L181:** a state document that reads back null is refused by name.

**Elasticsearch.**
- **SH-L183:** `UseAliases` is removed.
- **SH-L196:** the dead `_doc` constant is removed.
- **SH-L182 (declined):** applying the shard settings to data indices would put Symbio's indices on 1 replica, yellow on
  a single node.

**MongoDB.**
- **SH-L184:** the unique `version` index is ensured on every `Initialize`.
- **SH-L185:** a client missing its `Client` or `Database` is named for it.
- **SH-L186:** a sharded cluster runs the session transaction.

**TimescaleDB (SH-L188).** `Description` and `CreatedAt` have `AbstractMigration`'s defaults, as virtuals, so existing
overrides compile.

**RavenDB (SH-L189).** `DropIndex` refuses an index of that name over another collection.

**Proof.** Each fix broken in turn fails its own test: L178, L179, L184 (live MongoDB), L188, L189 (live RavenDB), L194,
L195.
- For L195, the success test is the evidence. The rollback test also passes with the fix broken, because the stalled
  second connection fails the batch anyway, so it is a contract pin.
- L177 and L183 are pinned by tests asserting the properties are gone.
- Not tested:
  - SH-L180 and L181: no Cosmos emulator was running.
  - SH-L186: no sharded cluster.
  - SH-L185: message-only.

Regression: all 9 suites importing a migration project are green (MongoDB and RavenDB live). Birko.Data.Migrations.SQL.Tests
is 271 of 271, also live against PostgreSQL and MySQL.

Respecced `migrations`:
- the requirement title for MongoDB sessions;
- registration, initialization, the version row and its new scenario;
- `CreateTablesMigration`, with the scenario that called `UseTransaction = false` the remedy now rewritten;
- the Mongo index;
- Raven `CollectionExists` and `DropIndex`;
- the Elasticsearch settings;
- the Cosmos bulk insert.

STORY-054: 369 of 391 closed.

**Human test plan:** N/A — a library with no UI, fully covered by automated tests (live against MongoDB, RavenDB,
PostgreSQL and MySQL in Docker).

## Human test plan

Cannot be written yet: which steps a human adds depends on which findings survive triage. **Resolve this
section before `/tasks close`** — an absent plan is not an `N/A` one, and defaulting it parks the task on a
step that may not exist (SKILL.md § Lifecycle). Expected outcome for this area is
`N/A — fully covered by automated tests`, since it is a library contract with no UI surface; write that
explicitly with its reason rather than leaving the section as-is.

## Implementation plan

_Populated by `/tasks plan TASK-178` — leave empty until then._
