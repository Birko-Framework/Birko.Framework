---
id: TASK-193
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
findings: [SH-L197, SH-L198, SH-L199, SH-L200, SH-L201, SH-L202, SH-L203, SH-L204, SH-L205, SH-L206, SH-L392, SH-T696-23]
pr: null
github-issue: null
jira-key: null
---

# Triage the 11 low spec-harvest findings in `repository-contract`

## Context

Filed by `/tasks intake --epic EPIC-014` on 2026-08-09, decomposing [[STORY-054]] — which held all
387 low findings as an unscheduled checklist. A checklist line is
filed, not scheduled: only `status: todo` **tasks** are ranked by `/tasks pick`, by the `Next up` snapshot,
or by [[fix-next]], so the whole backlog was invisible to every picker. This task owns the **10** findings
that fall in the `repository-contract` area.

**Findings:** `SH-L197`–`SH-L206` (contiguous), detailed in
[`SPEC-HARVEST-FINDINGS-2026-07-30.md`](../SPEC-HARVEST-FINDINGS-2026-07-30.md) § Low severity →
`### area: repository-contract`, lines 4220–4281.

**The contract under review** is specced in [`docs/specs/repository-contract.md`](../../../docs/specs/repository-contract.md), harvested from
9 source globs — `../Birko.Data.Repositories/*.cs`, `../Birko.Data.Core/ViewModels/*.cs`, `../Birko.Data.ViewModel/**/*.cs`, and 6 more. Every one of
them points into a **sibling repo**, so a fix here normally lands as three commits in three repos (production,
regression suite, this file) per CLAUDE.md § Integration model.

**These are unverified harvester claims, not confirmed defects.** Confirm each against the code before fixing.
The prior to carry in comes from the only findings anyone has checked by hand: of 15 high findings verified at
harvest time, **12 held exactly and 3 needed their scope corrected**, 0 were outright refuted — so expect
roughly a quarter to be imprecise rather than wrong. Refuting on the record is a valid close; a finding
silently dropped is one the next sweep re-raises and someone re-litigates from scratch.

**Ordering constraint — the spec currently documents these defects as shipped behaviour.** The harvest specced
what the code *does*, defects included, which is exactly what let it find them. So a behavioural fix leaves
`docs/specs/repository-contract.md` lying until `/specs regen repository-contract` runs, and **that spec diff is the fix's evidence**.

### Added by the 2026-10-12 spec regen (harvester claims, not reproduced)

- **SH-L392** — Repositories that override `Destroy`/`DestroyAsync` — the four MongoDB and four InfluxDB repositories, `AsyncRavenDBModelRepository`, `AsyncRavenDBRepository`, `AsyncCosmosDBModelRepository` — call `base.Destroy` (which destroys `Store`) and then destroy the unwrapped backend store again, so an undecorated store is destroyed twice

## Acceptance criteria

- [x] All 11 findings are marked **confirmed**, **confirmed-narrower**, or **refuted** against the code,
      with the verdict and its evidence (`file:line` + the mechanism, not just the rule) written back into
      `SPEC-HARVEST-FINDINGS-2026-07-30.md`. Every `Verdict:` line names the specific code it traced
- [x] Confirmed findings are fixed with a regression test, or explicitly waived with a recorded reason.
      Findings sharing a root cause are fixed **together**, not one edit each
- [x] Each regression test is **red-verified**: reverting the fix fails it. Report the split as numbers, and
      name any test that passes either way as a contract pin rather than as evidence
- [x] Any behavioural fix is followed by `/specs regen repository-contract`, with the spec diff reviewed as the change's
      evidence
- [x] A confirmed finding too large for this task is spawned via `/tasks spawn` — never left as a ticked box
      with the work undone
- [x] [[STORY-054]]'s **Progress** line and `finding-count` reflect this area's closed count

## Out of scope

- The other 377 low findings — they belong to the other 21 per-area tasks under [[STORY-054]].
- High-severity findings in this area — [[STORY-051]] owns those.
- Medium-severity findings in this area — [[TASK-162]] owns them. Where a fix closes both, do it once and
  cross-reference; don't split one edit across two tasks.
- **Test gaps.** Test coverage was explicitly out of scope for the harvest sweep, so a missing test is not a
  finding here — only a test a confirmed fix needs.
- Per-sub-repo spec trees, which would make this area's staleness measurable from its own repo — that's
  [[TASK-131]].

## Outcome (2026-12-30)

All 11 findings (plus the linked SH-T696-23) have verdicts. SH-L197 to SH-L206 are in SPEC-HARVEST-FINDINGS-2026-07-30.md.
SH-L392, added by a later regen, has no heading there, so its verdict is here. Totals: 6 fixed, 4 waived, 1 refuted.

**SH-L392 / SH-T696-23 — CONFIRMED, fixed.** Twenty repository `Destroy` / `DestroyAsync` overrides called `base.Destroy`,
which destroys `Store`, and then destroyed the unwrapped backend store, or dropped its table, a second time. This covered
MongoDB, InfluxDB, RavenDB and its view model, Cosmos DB, and the SQLite, PostgreSQL, MySQL and SQL Server repositories, sync
and async. Every decorator forwards `Destroy` (checked: Patterns, Tenant, EventSourcing, Localization, Validation,
Telemetry), so the base already reaches the backend, and no decorator was being bypassed by design. The overrides are
removed. Measured with a counting MongoDB store: 2 destroys with the old override, 1 now.

**Fixed.**
- **SH-L197 (narrower):** the misleading comment is corrected; writes already refuse a missing store.
- **SH-L199:** `RepositoryLocator.Destroy<TRepository, TSettings>` keys as `GetRepository` does.
- **SH-L200:** the create interface carries the `ILoadable` constraint.
- **SH-L201:** `AddOnInit` / `RemoveOnInit` take a nullable hook.
- **SH-L202:** the six null-tolerant `LoadFrom` overloads are nullable.

**Waived.**
- SH-L198: streaming needs a streaming store read.
- SH-L204: an async SQL repository interface is a feature.
- SH-L205: inferable `ReadOne` means a signature change.
- SH-L206 (narrower): `Create(null)` is `ArgumentNullException` since TASK-714; `Save(null)` returning `Guid.Empty` is the
  specced store rule.

**Refuted.** SH-L203: `ReadMode` no longer exists.

**Proof.**
- `Task193DoubleDestroyTests` (MongoDB): 2 destroys with the old override, 1 with the fix.
- `Task193RepositoryLocatorDestroyTests`: fails with the old key.
- SH-L200 to L202 are type-level; the build is their check.

Solution build green; all 126 test projects that import a changed project pass (live suites skip without their servers).

Respecced `repository-contract` (no per-backend Destroy override, the locator key) and `backend-store-implementations`
(its "destroy their store twice" requirement renamed to "once"). STORY-054: 255 of 391 closed.

**Human test plan:** N/A — a library contract with no UI, fully covered by automated tests.

## Human test plan

Cannot be written yet: which steps a human adds depends on which findings survive triage. **Resolve this
section before `/tasks close`** — an absent plan is not an `N/A` one, and defaulting it parks the task on a
step that may not exist (SKILL.md § Lifecycle). Expected outcome for this area is
`N/A — fully covered by automated tests`, since it is a library contract with no UI surface; write that
explicitly with its reason rather than leaving the section as-is.

## Implementation plan

_Populated by `/tasks plan TASK-193` — leave empty until then._

## Linked evidence — TASK-696 spec harvest (2026-10-21)

SH-T696-23: the `backend-store-implementations` harvest found the double destroy still present in
`AsyncRavenDBModelRepository.cs:69-72`, `AsyncMongoDBModelRepository.cs:72-75`, `AsyncSqLiteModelRepository.cs:96-99`, the
PostgreSQL / MySQL / SQL Server repositories (`:83`), Cosmos DB, InfluxDB, and the sync MongoDB / InfluxDB `Destroy`;
RavenDB's second database delete may throw. Not measured.
