---
id: TASK-185
parent: STORY-054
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
findings: [SH-L313, SH-L314, SH-L315, SH-L316, SH-L317, SH-L318, SH-L319, SH-L320, SH-L321, SH-L322, SH-L323, SH-L324, SH-L325, SH-L326, SH-L327]
pr: null
github-issue: null
jira-key: null
---

# Triage the 15 low spec-harvest findings in `tenant-isolation`

## Context

Filed by `/tasks intake --epic EPIC-014` on 2026-08-09, decomposing [[STORY-054]] — which held all
387 low findings as an unscheduled checklist. A checklist line is
filed, not scheduled: only `status: todo` **tasks** are ranked by `/tasks pick`, by the `Next up` snapshot,
or by [[fix-next]], so the whole backlog was invisible to every picker. This task owns the **15** findings
that fall in the `tenant-isolation` area.

**Findings:** `SH-L313`–`SH-L327` (contiguous), detailed in
[`SPEC-HARVEST-FINDINGS-2026-07-30.md`](../SPEC-HARVEST-FINDINGS-2026-07-30.md) § Low severity →
`### area: tenant-isolation`, lines 4932–5023.

**The contract under review** is specced in [`docs/specs/tenant-isolation.md`](../../../docs/specs/tenant-isolation.md), harvested from
5 source globs — `../Birko.Data.Tenant/**/*.cs`, `../Birko.Security.AspNetCore/Tenant/*.cs`, `../Birko.Security.AspNetCore/Extensions/TenantHeaderGuardExtensions.cs`, and 2 more. Every one of
them points into a **sibling repo**, so a fix here normally lands as three commits in three repos (production,
regression suite, this file) per CLAUDE.md § Integration model.

**These are unverified harvester claims, not confirmed defects.** Confirm each against the code before fixing.
The prior to carry in comes from the only findings anyone has checked by hand: of 15 high findings verified at
harvest time, **12 held exactly and 3 needed their scope corrected**, 0 were outright refuted — so expect
roughly a quarter to be imprecise rather than wrong. Refuting on the record is a valid close; a finding
silently dropped is one the next sweep re-raises and someone re-litigates from scratch.

**Ordering constraint — the spec currently documents these defects as shipped behaviour.** The harvest specced
what the code *does*, defects included, which is exactly what let it find them. So a behavioural fix leaves
`docs/specs/tenant-isolation.md` lying until `/specs regen tenant-isolation` runs, and **that spec diff is the fix's evidence**.

## Acceptance criteria

- [x] All 15 findings are marked **confirmed**, **confirmed-narrower**, or **refuted** against the code,
      with the verdict and its evidence (`file:line` + the mechanism, not just the rule) written back into
      `SPEC-HARVEST-FINDINGS-2026-07-30.md`. Every `Verdict:` line names the specific code it traced
- [x] Confirmed findings are fixed with a regression test, or explicitly waived with a recorded reason.
      Findings sharing a root cause are fixed **together**, not one edit each
- [x] Each regression test is **red-verified**: reverting the fix fails it. Report the split as numbers, and
      name any test that passes either way as a contract pin rather than as evidence
- [x] Any behavioural fix is followed by `/specs regen tenant-isolation`, with the spec diff reviewed as the change's
      evidence
- [x] A confirmed finding too large for this task is spawned via `/tasks spawn` — never left as a ticked box
      with the work undone
- [x] [[STORY-054]]'s **Progress** line and `finding-count` reflect this area's closed count

## Out of scope

- The other 372 low findings — they belong to the other 21 per-area tasks under [[STORY-054]].
- High-severity findings in this area — [[STORY-051]] owns those.
- Medium-severity findings in this area — [[TASK-161]] owns them. Where a fix closes both, do it once and
  cross-reference; don't split one edit across two tasks.
- **Test gaps.** Test coverage was explicitly out of scope for the harvest sweep, so a missing test is not a
  finding here — only a test a confirmed fix needs.
- Per-sub-repo spec trees, which would make this area's staleness measurable from its own repo — that's
  [[TASK-131]].

## Human test plan

N/A — fully covered by automated tests: the eight surviving findings are library contracts and one HTTP status, each asserted by a test (Task185* in four projects); there is no UI surface.

## Implementation plan

_Populated by `/tasks plan TASK-185` — leave empty until then._

## Implementation plan

Drafted 2026-12-14 by /fix-next (no grill: nobody to ask; the one decision, SH-L316, was put to the user and answered).

1. **SH-L313** — `TenantStoreWrapper.Create` / `AsyncTenantStoreWrapper.CreateAsync`: `ArgumentNullException.ThrowIfNull(item)`
   first, the same exception every store throws (TASK-714), instead of an NRE in `SetTenantGuidIfNeeded`.
2. **SH-L316** — `Birko.Data.Tenant` `TenantMiddleware`: a required but missing tenant answers **400** (the user's
   decision), same JSON body.
3. **SH-L317** — `ResolveTenantName`: an empty name header falls through to `CustomTenantNameResolver`.
4. **SH-L323** — `TenantSyncQueue`: the context field is non-nullable; `CurrentTenantGuid` becomes `Guid?`, so "no
   tenant" is not `Guid.Empty`.
5. **SH-L324** — `TenantEventEnricher.EnrichAsync` / `TenantEventScopeAccessor.RunWithScopeAsync` declare `EventContext?`,
   as they already behave.
6. **SH-L325** — `TenantContextAdapter` / `SubdomainTenantResolver` throw `ArgumentNullException` for a null dependency.
7. **SH-L326** — `ModelByTenant.Filter` captures the tenant in a local, so reassigning `TenantGuid` afterwards does not
   change a built predicate.
8. **SH-L327** — bulk create (sync and async) materializes once and stamps every item before the inner store sees it,
   so a Strict refusal is thrown before the inner create starts, and stamping runs once.

Tests per finding in the four test projects (Birko.Data.Tenant, Birko.Security.AspNetCore, Birko.EventBus.Tenant,
Birko.Data.Sync.Tenant); each proven against the old code.

## Outcome

Of the 15 low findings in `tenant-isolation`, 7 no longer held (SH-L314, L315 fixed by TASK-708; SH-L318 is TASK-127's
decision; SH-L319–L322 went with the tenant sync provider's rewrite) and 8 were fixed: a null create through the tenant
wrapper is refused with `ArgumentNullException` (SH-L313, narrower than filed: update and delete were already safe); a
required but missing tenant answers 400, not 401 (SH-L316, the user's decision); an empty tenant-name header lets the
custom name resolver run (SH-L317); the sync queue's tenant is null, not `Guid.Empty`, with no tenant (SH-L323); the
event enricher and scope accessor declare the null context they accept (SH-L324); `TenantContextAdapter` and
`SubdomainTenantResolver` refuse null dependencies at construction (SH-L325); `ModelByTenant.Filter()` captures the
tenant when it runs (SH-L326); bulk create materializes and stamps every item before the inner store sees the batch, so a
Strict refusal comes first (SH-L327).

Step 6: 8 of the 13 new tests fail on the old code (named in the log); 5 are contract pins.

Judgement calls: SH-L323 changes the protected `CurrentTenantGuid` to `Guid?` rather than keeping `Guid` and documenting
`Guid.Empty`; no subclass exists in any consumer, and the zero guid as "no tenant" is the defect. SH-L324 is a signature
change only; its tests pin behaviour that did not change. 401 → 400 affects no consumer (none sets `RequireTenant`).

Flagged, not fixed: nothing. Merge gate: standards pass; intent pass; correctness 1 finding (three docs still said 401: the RequireTenant XML doc, Birko.Data.Tenant CLAUDE.md and README) fixed in this change; security pass (no boundary weakened); comments pass. Out-of-scope: 4 boundary, 0 spawned. The spec `tenant-isolation` is updated to the new behaviour.

## Progress log

- step 2 — picked; ranked above TASK-164 because two of its findings (SH-L314 tenant cleared outside try/finally, SH-L318 a per-item TenantGuid overwritten in an all-tenants scope) are cross-tenant candidates (key 1), above TASK-164's silent wrong-database store-cache collisions; both reachable only through internal use / configuration (key 2)
- step 3 — verified against the code of 2026-12-14. Stale/refuted (7): SH-L314, SH-L315 (fixed by TASK-708: the clear is in a finally and only when this middleware set a tenant), SH-L318 (refuted: TASK-127, the user's decision, stamps the ambient tenant in an all-tenants scope when one is set, and the doc now says so), SH-L319–SH-L322 (the tenant sync provider was rewritten: it builds TenantSyncResult with TenantName, the rethrow-only catch, ReportProgress and TenantSyncKnowledgeItem are gone). Held (8): SH-L313 rescoped narrower (Update/Delete(null) are safe now; only Create(null) NREs in SetTenantGuidIfNeeded, where every store throws ArgumentNullException since TASK-714), SH-L316 (still 401; the user decided 400), SH-L317, SH-L323, SH-L324, SH-L325 (both constructors), SH-L326, SH-L327 (sync and async)
- step 3b — planned in the task (8 fixes in 4 projects, 6 criteria); no grill: nobody to ask, SH-L316 decided by the user (400)
- step 5 — fix in Birko.Data.Tenant (TenantStoreWrapper, AsyncTenantStoreWrapper, TenantBulkStoreWrapper, AsyncTenantBulkStoreWrapper, ModelByTenant, TenantMiddleware), Birko.Data.Sync.Tenant (TenantSyncQueue), Birko.EventBus.Tenant (TenantEventEnricher, TenantEventScopeAccessor), Birko.Security.AspNetCore (TenantContextAdapter, SubdomainTenantResolver); tests Task185TenantLowFindingsTests (7), Task185ConstructorGuardTests (2), Task185NullableContextTests (2), Task185QueueTenantTests (2); suites green: Data.Tenant 126, Security.AspNetCore 201, EventBus.Tenant 28, Data.Sync.Tenant 43
- step 6 — reverted the production files, kept the tests: 8/13 failed; fix-dependent = A_null_create_is_refused_with_ArgumentNullException_sync_and_async, A_missing_required_tenant_answers_400, An_empty_name_header_still_lets_the_custom_name_resolver_run, A_built_tenant_filter_keeps_the_tenant_it_was_built_with, A_Strict_bulk_create_with_no_tenant_is_refused_before_the_inner_store_starts, TenantContextAdapter_refuses_a_null_context, SubdomainTenantResolver_refuses_a_null_lookup, With_no_tenant_the_current_tenant_is_null_not_Guid_Empty; contract pins = A_non_empty_name_header_still_wins_over_the_resolver, A_bulk_create_reads_its_input_once_and_stamps_every_item, With_a_tenant_it_is_that_tenant, EnrichAsync_accepts_a_null_context, RunWithScopeAsync_runs_the_body_with_a_null_context (SH-L324 is a signature change: before, these calls compiled only with CS8625)
- step 7 — respecced tenant-isolation; requirements changed: create refuses null, bulk create stamps before the inner store, ModelByTenant captures the tenant, missing required tenant is 400, empty name header falls through, constructor guards (adapter, subdomain resolver), EnrichAsync takes EventContext?, sync queue tenant null with none
- step 8 — handed to /tasks close --unattended; outcome in status:, commit in git log
