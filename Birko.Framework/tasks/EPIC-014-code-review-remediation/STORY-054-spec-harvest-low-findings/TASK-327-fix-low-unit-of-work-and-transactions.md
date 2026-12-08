---
id: TASK-327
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
findings: [SH-L389, SH-L390, SH-L391]
pr: null
github-issue: null
jira-key: null
---

# Fix the 3 verified low findings in `unit-of-work-and-transactions`

## Context

Filed by [[TASK-195]] on 2026-09-08, which rated, ID'd and folded in the 16 findings recovered from the
harvest's lost first-schema pass. `unit-of-work-and-transactions` is one of the **three areas that had no per-area task at all**,
because the 44 tasks under [[STORY-053]]/[[STORY-054]] cover only the 22 areas that had rated findings —
and these three are precisely the ones that did not. Folding ids in without creating this task would have
left them exactly as they were: filed, and scheduled by nothing.

⚠ **These are not triage tasks, and that is the one way they differ from their 44 siblings.** Every
finding below was **hand-verified against the code on 2026-09-08** as part of the rating pass, so the
verdict is already in the findings doc. There is no confirm-or-refute step: the work is the fix.

| Finding | Verdict | Claim |
|---|---|---|
| `SH-L389` | CONFIRMED | `SqlUnitOfWork` is declared in the global namespace |
| `SH-L390` | CONFIRMED | `SqlTransactionContext`'s constructor performs no null validation |
| `SH-L391` | CONFIRMED | `response.OriginalException!` is null-suppressed but can be null on a ServerError-only response |

Detail — including each verdict and what was measured — in
[`SPEC-HARVEST-FINDINGS-2026-07-30.md`](../SPEC-HARVEST-FINDINGS-2026-07-30.md) § Low severity →
`### area: unit-of-work-and-transactions`. The recovered originals are in
[`STORY-055/RECOVERED-FINDINGS.md`](../STORY-055-spec-harvest-unrated-areas/RECOVERED-FINDINGS.md).

**The contract under review** is specced in [`docs/specs/unit-of-work-and-transactions.md`](../../../docs/specs/unit-of-work-and-transactions.md). Its
sources point into **sibling repos**, so a fix here normally lands as three commits in three repos
(production, regression suite, this file) per CLAUDE.md § Integration model.

**Why P2:** none of the three changes behaviour today. `SH-L389` is reachable as it stands (a global-namespace type needs no using, and `SqlUnitOfWork.FromStore` is in live use), `SH-L390` turns a bad argument into an NRE later instead of an `ArgumentNullException` now, and `SH-L391` is a misleading null-suppression that is legal at runtime.

⚠ **`SH-L389` is the one with a blast radius, and it is the opposite of what it looks like.** Moving `SqlUnitOfWork` into `Birko.Data.SQL.UnitOfWork` is the obviously-correct fix **and it breaks every existing caller**, which currently resolves the type with no using at all. Measure the consumer count before doing it (3 `.cs` files name it today) and land the using in the same change, per the polyrepo three-commit rule.

`SH-L390` should follow whatever [[TASK-323]] decides about guard-versus-throw, so the framework has one answer to *"what does a null argument do"* rather than two.

**Ordering constraint — the spec documents these defects as shipped behaviour.** The harvest specced what
the code *does*, defects included. So a behavioural fix leaves `docs/specs/unit-of-work-and-transactions.md` lying until
`/specs regen unit-of-work-and-transactions` runs, and **that spec diff is the fix's evidence**.

## Acceptance criteria

- [x] All 3 findings are fixed with a regression test, or explicitly waived with a recorded reason. Findings sharing a
      root cause are fixed **together**, not one edit each
- [x] Each regression test is **red-verified**: reverting the fix fails it. Report the split as numbers,
      and name any test that passes either way as a contract pin rather than as evidence
- [x] ⚠ The assertion is the **observed state**, never that no exception was thrown. § Conventions records
      several defects hidden by exactly that assertion, including one in this epic that hid a live MSSql
      failure for weeks
- [x] Any public-surface change (a signature, a namespace, a nullable annotation) is preceded by a
      **measured** consumer blast radius across all 16 consumer repos, and the count is written into the
      task — not asserted
- [x] `/specs regen unit-of-work-and-transactions` run after any behavioural fix, with the spec diff reviewed as the evidence
- [x] Anything too large for this task is spawned via `/tasks spawn` — never left as a ticked box with the
      work undone, and never as an `## Out of scope` sentence describing work
- [x] [[STORY-054]]'s task table and `finding-count` reflect this area's closed count

## Out of scope

- **Re-verifying the findings.** Done on 2026-09-08; the verdicts are in the findings doc. If the code has
  moved since and a verdict no longer holds, that is a regression — say so and re-measure rather than
  silently fixing something else.
- The other severity tier of this same area — its medium findings are [[TASK-325]].
- **The five recovered findings that were duplicates.** `SLI-1`→`SH-M307`, `SLI-2`/`SLI-3`→`SH-M316`
  ([[TASK-163]]), `SLI-4`→`SH-L297`, `SLI-6`→`SH-L298` ([[TASK-182]]). They are cross-referenced in the
  findings doc, not re-filed here.
- **Test gaps.** Test coverage was out of scope for the harvest sweep, so a missing test is not a finding
  here — only a test a fix needs.

## Human test plan

N/A — library contracts with no UI surface; the proof is the regression tests and their red-verification.

## Implementation plan

_Populated by `/tasks plan TASK-327` — leave empty until then._

## Outcome

Three small findings in the transaction code, all fixed:
- **SH-L390:** `SqlTransactionContext` now refuses a null connection or transaction with `ArgumentNullException` naming
  it, instead of passing the null to every enlisted store, where it surfaced as a NullReferenceException at the first
  command. Every constructor call (SqlUnitOfWork and tests) passes real objects.
- **SH-L391:** `ElasticSearchUnitOfWork`'s server-error path no longer passes `OriginalException!`; with no inner
  exception it uses the message-only constructor. Runtime behaviour is unchanged (null was legal); the `!` asserted the
  opposite of the line above it.
- **SH-L389 (the user's decision, after the measured blast radius below):** `SqlUnitOfWork` moved from the global
  namespace to `Birko.Data.SQL.UnitOfWork`, beside its siblings. `using Birko.Data.SQL.UnitOfWork;` added to the 38
  framework files that use it in code (of the 48 that name it; the other 10 mention it only in comments, in projects
  that do not reference Birko.Data.SQL). Symbio: one line (`SqlTransactionBoundary.cs:5`, an alias
  `global::SqlUnitOfWork`) needs the new name; its session was told, since Symbio compiles this working tree.

- **Proof (step 6):** fixes reverted, the new tests run: `Task327SqlTransactionContextTests` 2/3 failed,
  fix-dependent = `A_null_connection_is_refused_by_name`, `A_null_transaction_is_refused_by_name`; contract pin =
  `A_valid_pair_is_held_as_given`. `ElasticSearchUnitOfWorkCommitFailureTests.A_server_error_commit_names_the_servers_reason`
  passes either way: a contract pin, since SH-L391 changes no runtime behaviour. SH-L389's guard,
  `SqlUnitOfWork_is_in_the_sql_unit_of_work_namespace`, cannot compile without the move (the namespace would not exist).
- **Checked:** the whole solution and the Birko.Sandbox harness build; Birko.Data.SQL 1287, SqLite 3307, SQL.Caching
  43, EventSourcing.SQL 37, Localization.SQL 148, Migrations.SQL 267, Outbox.Stores 168, ElasticSearch 797, all green.
- **Blast radius, measured 2026-12-07:** 18 consumer repos; only Symbio names `SqlUnitOfWork` (4 files, one in code).
- **Judgement calls:** SH-L391 chooses the constructor at the call site rather than making
  `UnitOfWorkException(string, Exception)` take `Exception?`, which would be a public nullability change for a reader
  annotation. I recommended waiving SH-L389 (no behaviour problem; 52 file edits across two repos); the user chose the fix.
- **Spec:** `unit-of-work-and-transactions`: the context requirement's title and its null scenario, the namespace
  scenario and the inner-exception wording; scoped edit, evidence pass not re-run.
- **Flagged, not fixed:** none. Symbio's one-line change is its own session's.

## Progress log

- step 2 — picked; ranked first of the remaining pool: three verified findings with no open design question in two of
  them (key 4), where the 21 triage tasks are finding bundles still to be confirmed (key 5) and TASK-146/233/330/478
  are decisions, TASK-148 blocked
- step 3 — verified: held, all three, 2026-12-07. SH-L389: `Birko.Data.SQL/UnitOfWork/SqlUnitOfWork.cs` still has no
  `namespace`. SH-L390: `SqlTransactionContext(DbConnection, DbTransaction)` still assigns both unguarded.
  SH-L391: `ElasticSearchUnitOfWork` (now line 208) still passes `response.OriginalException!` one line after reading
  it with `?.`. Blast radius of moving SH-L389's type into a namespace, measured: 48 framework files (15 production, 33
  tests) and 4 Symbio files (of 18 consumer repos; no other consumer) name `SqlUnitOfWork` with no `using`
- step 3b — not planned: three one-place findings with verified verdicts and no unknowns; SH-L389's decision asked
  and answered in the session
- step 4 — layer: local (Symbio's alias line is a consumer follow-up, told)
- step 5 — fix in SqlTransactionContext, ElasticSearchUnitOfWork, SqlUnitOfWork (namespace) + 38 usings; tests in
  Task327SqlTransactionContextTests and ElasticSearchUnitOfWorkCommitFailureTests; suites green
- step 6 — reverted fix: 2/3 failed; fix-dependent = the two null tests; contract pins = valid pair, the ES server-error test
- step 7 — respecced unit-of-work-and-transactions; requirements changed: SQL transaction context (title, null
  scenario), the SqlUnitOfWork namespace scenario, the ES inner-exception sentence
- step 8 — closed inline (single-branch): one commit; outcome in status:, commit in git log

## After the push (2026-12-07)

CI on 7b9ef1a8: build-and-test, live-tests and helper-scripts green; wiki-snippets red, because the wiki's "SQL
Databases" page names `SqlUnitOfWork` and the snippet prelude (`ci/wiki-snippets/extract.py`) had no
`using Birko.Data.SQL.UnitOfWork;`. Added there, beside the other Birko usings the wiki's examples rely on; the wiki
page itself is unchanged, since its examples carry no usings of their own.
