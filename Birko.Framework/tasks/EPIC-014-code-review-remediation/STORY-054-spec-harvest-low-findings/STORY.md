---
id: STORY-054
parent: EPIC-014
status: done
created: 2026-07-30
source: SPEC-HARVEST-FINDINGS-2026-07-30.md
severity: low
finding-count: 391
finding-ids: SH-L001 … SH-L391
---

# Spec-harvest — low findings

## Progress

**391 / 391 closed by this story's tasks.** Story done 2026-12-31: the two spawned tasks closed too ([[TASK-1171]] index DDL in the caller's transaction, [[TASK-1168]] no public SELECT builder over raw names). All 23 of `data-sync` ([[TASK-177]], done 2026-12-31): 11 fixed (SH-L061 narrower), 2 documented (SH-L056, L066), 3 waived (SH-L059, L060, L077), 2 already fixed (SH-L063, L068), 4 obsolete (SH-L069 to L072: the per-backend packages were replaced), 1 refuted (SH-L065). All 22 of `migrations` ([[TASK-178]], done 2026-12-30): 14 fixed (SH-L185, L196 narrower), 2 documented (SH-L182, L190), 4 already fixed (SH-L175, L176, L191, L192), 2 refuted (SH-L187 by TASK-722's measurement, SH-L193). All 21 of `workflow-state-machine` ([[TASK-179]], done 2026-12-30): 15 fixed (SH-L370, L376 narrower), 1 documented (SH-L379), 2 waived (SH-L383, L384: design decisions), 1 already fixed (SH-L372), 2 obsolete (SH-L368, L369: the package was deleted). All 20 of `views-and-aggregation` ([[TASK-180]], done 2026-12-30): 17 fixed (SH-L350, L354, L359, L360, L361 narrower), 2 already fixed (SH-L357, L366), 1 refuted by the user's decision (SH-L365, TASK-886). All 19 of `validation-and-rules` ([[TASK-181]], done 2026-12-30): 17 fixed (SH-L334, L335, L344, L345 narrower), 1 refuted (SH-L332), 1 already fixed (SH-L336). All 18 of `settings-configuration-chain` ([[TASK-183]], done 2026-12-30): 17 fixed (SH-L250 and L267 narrower), 1 already fixed (SH-L259, TASK-724). All 14 of `entity-tagging` ([[TASK-186]], done 2026-12-30): 10 fixed or documented (SH-L091 and L099 narrower), 4 waived (SH-L089, L095 narrower; L093, L096 features). All 11 of `repository-contract` ([[TASK-193]], done 2026-12-30): 6 fixed (SH-L392 with SH-T696-23: twenty repositories destroyed their store twice; SH-L197 narrower), 4 waived (SH-L198, L204, L205, L206 narrower), 1 refuted (SH-L203, stale). All 10 of `schema-index-and-ddl` ([[TASK-192]], done 2026-12-30): 6 fixed (SH-L211 narrower), 1 already fixed (SH-L214), 1 waived (SH-L212), 1 refuted by measurement (SH-L213), 1 spawned (SH-L215 → [[TASK-1171]]). All 10 of `serialization` ([[TASK-191]], done 2026-12-30): 5 fixed (SH-L240, L244, L247, L249; L248 documented), 4 waived (SH-L241 and L242 per CR-M243, L243, L246), 1 refuted by measurement (SH-L245). All 13 of `specifications-and-paging` ([[TASK-188]], done 2026-12-30): 12 fixed (SH-L278 by the user's decision: a page-size cap, 1000 by default; SH-L269, L271, L276 narrower), 1 waived (SH-L270). All 13 of `store-decorator-composition` ([[TASK-187]], done 2026-12-30): 11 fixed (SH-L300, L308, L309 by the user's decisions: the stored PrevUpdatedAt, an explicit `AuditPrincipalScope`, a separate `TimestampImportScope`), 2 waived (SH-L306 narrower, L310). All 13 of `filter-expression-translation` ([[TASK-189]], done 2026-12-30): 7 fixed here (SH-L133, L142 narrower), 5 already fixed (SH-L131, L132, L139, L140 measured; L141 by TASK-559), SH-L138 confirmed by measurement and spawned to [[TASK-1168]] (an API-shape change). All 13 of `bulk-filter-operations` ([[TASK-190]], done 2026-12-30): 9 confirmed (7 fixed here, SH-L028 and L030 already fixed by TASK-154 and TASK-170), 4 waived with reasons (SH-L027, L033, L035, L037, all narrower; SH-L027's missing connector is already refused at init by TASK-170). All 19 of `store-crud-contract` ([[TASK-182]], done 2026-12-29): 12 confirmed and fixed (SH-L289 a parameter rename across 64 files), 4 waived with reasons (SH-L291, L292, L293 narrower, L298 narrower), 3 refuted (SH-L286; L290 and L294 stale, L294's nit fixed); SH-L284 and L287 were already fixed by TASK-714 and TASK-555. All 15 of `tenant-isolation` ([[TASK-185]], done 2026-12-14): 8 held (1 narrower, SH-L313) and fixed (SH-L316 by the user's decision, 400), 7 no longer held (SH-L314, L315 fixed by TASK-708; SH-L318 is TASK-127's decision; SH-L319–L322 removed with the tenant sync rewrite). All 1 of `core-model-contracts` ([[TASK-326]], done 2026-12-08): confirmed, fixed by annotating the parameter nullable (the user's decision). All 3 of `unit-of-work-and-transactions` ([[TASK-327]], done 2026-12-07): 3 confirmed, 0 refuted, all fixed (SH-L389 by the user's decision, a namespace move). All 23 of `security-and-authorization` ([[TASK-176]], done 2026-11-06): 20 confirmed, 3 narrower (SH-L217, SH-L225, SH-L226), 0 refuted; all fixed, [[TASK-823]] spawned. All 10 of `entity-localization` ([[TASK-194]], done 2026-10-19): 8 confirmed, 2 narrower (SH-L081, SH-L082), 0 refuted; 9 fixed there (three by the user's decisions: bad field names refused, unknown order-by refused, the four-part key), SH-L087 handed to [[TASK-681]]. All 17 of `caching` ([[TASK-184]], done 2026-10-18): 16 confirmed (2 found fixed by TASK-169), 1 narrower (SH-L047, documented by the user's decision), 0 refuted. All 29 of `event-bus-and-messaging` ([[TASK-174]], done 2026-10-18): 23 confirmed,
6 narrower; unused options refused until [[TASK-668]] (user decision). All 24 of `background-jobs` ([[TASK-175]], done 2026-10-18): 19 confirmed,
3 narrower (`SH-L014`, `SH-L015`, `SH-L017`), 2 refuted (`SH-L008`, `SH-L019`); `SH-L016` found fixed by TASK-663, `SH-L017` and
`SH-L021` waived in part, [[TASK-667]] spawned and fixed first. All 31 of `llm-provider-and-agents` ([[TASK-173]], done 2026-10-18):
27 confirmed (1 narrower, `SH-L149`, waived by design), 4 refuted (`SH-L152`, `SH-L155`, `SH-L157`, `SH-L163`); 22 fixed there,
`SH-L144` / `SH-L145` / `SH-L167` found fixed earlier, `SH-L159` spawned as [[TASK-660]]. The rest are unverified harvester claims. Per-finding detail is in
[`SPEC-HARVEST-FINDINGS-2026-07-30.md`](../SPEC-HARVEST-FINDINGS-2026-07-30.md) § Low severity.

## User story

As a maintainer, I want the **low**-severity spec-harvest findings available as a triaged backlog, so that
cheap correctness and documentation wins can be picked up opportunistically without re-reading the sweep.

## Scope

The 387 low findings `SH-L001 … SH-L387` across 22 areas. Low is: contract/doc divergence, a defect behind
an unlikely configuration, a missing guard with no data consequence, or an inconsistency between two
backends that no consumer currently depends on.

Expect a higher refute rate here than in the highs. A low finding is often the harvester noticing that code
and its own doc comment disagree — which is sometimes a defect, sometimes a stale comment, and sometimes
the harvester misreading a deliberate asymmetry. Refuting on the record is a valid close.

## Tasks

**Decomposed 2026-08-09** by `/tasks intake --epic EPIC-014`, into **22 per-area triage tasks** —
[[TASK-173]] … [[TASK-194]], one per `### area:` section of the findings doc, each carrying that area's
explicit contiguous `SH-L` id list.

This is the batching the earlier note already called for, made schedulable. The "extract on demand" policy
was the reason none of these 387 had been picked in the ten days since filing: only `status: todo` tasks are
ranked by `/tasks pick`, by the `Next up` snapshot, or by [[fix-next]], so a finding parked as a bullet is
invisible to all three. [[STORY-027]] closed 418 lows by batching per area; this is the same instinct with
the tasks actually written down.

| Task | Area | Findings |
|---|---|---|
| [[TASK-173]] | `llm-provider-and-agents` | 31 (`SH-L144`–`SH-L174`) |
| [[TASK-174]] | `event-bus-and-messaging` | 29 (`SH-L102`–`SH-L130`) |
| [[TASK-175]] | `background-jobs` | 24 (`SH-L001`–`SH-L024`) |
| [[TASK-176]] | `security-and-authorization` | 23 (`SH-L217`–`SH-L239`) |
| [[TASK-177]] | `data-sync` | 23 (`SH-L055`–`SH-L077`) |
| [[TASK-178]] | `migrations` | 22 (`SH-L175`–`SH-L196`) |
| [[TASK-179]] | `workflow-state-machine` | 21 (`SH-L367`–`SH-L387`) |
| [[TASK-180]] | `views-and-aggregation` | 20 (`SH-L347`–`SH-L366`) |
| [[TASK-181]] | `validation-and-rules` | 19 (`SH-L328`–`SH-L346`) |
| [[TASK-182]] | `store-crud-contract` | 19 (`SH-L281`–`SH-L299`) |
| [[TASK-183]] | `settings-configuration-chain` | 18 (`SH-L250`–`SH-L267`) |
| [[TASK-184]] | `caching` | 17 (`SH-L038`–`SH-L054`) |
| [[TASK-185]] | `tenant-isolation` | 15 (`SH-L313`–`SH-L327`) |
| [[TASK-186]] | `entity-tagging` | 14 (`SH-L088`–`SH-L101`) |
| [[TASK-187]] | `store-decorator-composition` | 13 (`SH-L300`–`SH-L312`) |
| [[TASK-188]] | `specifications-and-paging` | 13 (`SH-L268`–`SH-L280`) |
| [[TASK-189]] | `filter-expression-translation` | 13 (`SH-L131`–`SH-L143`) |
| [[TASK-190]] | `bulk-filter-operations` | 13 (`SH-L025`–`SH-L037`) |
| [[TASK-191]] | `serialization` | 10 (`SH-L240`–`SH-L249`) |
| [[TASK-192]] | `schema-index-and-ddl` | 10 (`SH-L207`–`SH-L216`) |
| [[TASK-193]] | `repository-contract` | 10 (`SH-L197`–`SH-L206`) |
| [[TASK-194]] | `entity-localization` | 10 (`SH-L078`–`SH-L087`) |

### ⚠ Three areas folded in on 2026-09-08 — and they are FIX tasks, not triage tasks

[[TASK-195]] rated, ID'd and folded the 16 findings recovered from the harvest's lost first-schema pass.
Three of those areas had **no per-area task at all** — the table above covers the 22 areas that had rated
findings, and these three are exactly the ones that did not. Every finding below was **hand-verified
against the code** during that rating pass, so the verdict is already in the findings doc and there is no
confirm-or-refute step: the work is the fix. That is the one way these differ from the 20 tasks above.

| Task | Area | Findings | Priority |
|---|---|---|
| [[TASK-327]] | `unit-of-work-and-transactions` | 3 (`SH-L389`–`SH-L391`), done 2026-12-07 |
| [[TASK-326]] | `core-model-contracts` | 1 (`SH-L388`), done 2026-12-08 |

**Only 11 of the 16 recovered findings survived**: five were exact duplicates of findings already filed
under `store-crud-contract`, which globs the same `AbstractStore.cs` / `AbstractAsyncStore.cs` files. They
are cross-referenced in the findings doc's § *Coverage gaps*, not re-filed. Two of the five were known
before the pass; three were found by checking every recovered finding against the overlapping areas.


All P2 — low severity is the intake ladder's suggestion tier regardless of theme. [[fix-next]] ranks by
blast radius, so a low finding on a tenancy surface still outranks a medium one on a doc comment.

**Where a low and a medium finding in the same area are one edit, do it once** and cross-reference — the
paired medium task is named in each task's Out-of-scope section. [[TASK-182]] additionally owns `SH-L297`
and `SH-L298`, which are exact duplicates of `SLI-4` / `SLI-6` from the recovered set ([[TASK-195]]).

## Acceptance criteria

- [ ] Every low finding is confirmed, refuted, or explicitly deferred with a reason
- [ ] Confirmed lows are fixed (batched by area where that is cheaper) with tests where behaviour changes
- [ ] Any finding whose fix changes behaviour triggers a `/specs regen` of its area, with the spec diff
      reviewed

## Human test plan

N/A — this is a tracking story. Each extracted task carries its own plan.
