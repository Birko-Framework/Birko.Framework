---
id: STORY-053
parent: EPIC-014
status: done
created: 2026-07-30
source: SPEC-HARVEST-FINDINGS-2026-07-30.md
severity: medium
finding-count: 428
finding-ids: SH-M001 … SH-M428
---

# Spec-harvest — medium findings

## Progress

**428 / 428 closed by this story's tasks.** All 9 of `workflow-state-machine` ([[TASK-172]], done 2026-12-15): 6 fixed (SH-M414, M416, M419 by the user's decisions), SH-M421 narrower and fixed, SH-M418 and M420 stale (TASK-1032's single store). (Recounted at TASK-164 from the task files; the 414 written at TASK-167 was 10 short.) All 15 of `settings-configuration-chain` ([[TASK-164]], done 2026-12-15): 4 already fixed (SH-M279, M280, M282, M284), 10 fixed (SH-M286–M288 narrower: StoreLocator already threw on the collision), SH-M283 refuted by the user's decision. All 14 of `serialization` ([[TASK-167]], done 2026-12-15): 11 confirmed and fixed (SH-M266, M268–M271, M273 by the user's decisions), SH-M265 confirmed and waived by the user's decision (writing as the declared type stays; documented), SH-M261 confirmed-narrower and documented (.NET's default reader settings already refuse a DTD), SH-M272 confirmed-narrower and made explicit. All 15 of `entity-tagging` ([[TASK-166]], done 2026-12-14): 13 held and fixed (SH-M084, M087, M088, M093, M094, M096 by the user's decisions; SH-M084 with Symbio's schema change), SH-M091 refuted at review, SH-M086 already fixed by TASK-147. All 14 of `entity-localization` ([[TASK-168]], done 2026-10-19): 13 confirmed, 1 narrower (SH-M076, half fixed by TASK-555); 9 fixed there, SH-M070/M082 handed to [[TASK-681]], SH-M081 to [[TASK-679]], SH-M074 to [[TASK-680]], SH-M083 spawned as [[TASK-683]]. All 14 of `caching` ([[TASK-169]], done 2026-10-18): 13 confirmed, 1 found fixed (SH-M041); all fixed there except SH-M044's after-commit half, spawned as [[TASK-669]]. All 24 of `event-bus-and-messaging` ([[TASK-155]], done 2026-10-18): 18 confirmed,
4 narrower, 0 refuted; 3 found fixed earlier (SH-M099, SH-M115, SH-M120). All 21 of `background-jobs` ([[TASK-158]], done 2026-10-18): 18 confirmed,
3 narrower; 12 fixed there (SH-M012 / SH-M013 on SQL, Mongo, ES and Raven), the rest spawned as [[TASK-661]] (Cosmos), [[TASK-662]]
(nullable `MaxRetries`, decided by the user), [[TASK-663]] (Redis, priority decided by the user), [[TASK-664]] (reclaim everywhere). All 20 of `llm-provider-and-agents` ([[TASK-160]], done 2026-10-18): 19 confirmed,
1 narrower (`SH-M155`); 18 fixed there, `SH-M152` found fixed by [[TASK-544]], `SH-M169` half fixed by [[TASK-534]]. All 36 of `views-and-aggregation` ([[TASK-151]], done 2026-10-16): all
confirmed (5 wider), 33 fixed there, 3 found fixed earlier. All 33 of `migrations` ([[TASK-152]], done 2026-10-15): all confirmed
(2 wider, 2 narrower), 25 fixed there, 8 found fixed earlier. All 15 of `security-and-authorization` ([[TASK-165]], done 2026-10-15): 13
confirmed and 2 narrower, all 15 fixed. All 22 of `validation-and-rules` ([[TASK-156]], done 2026-10-15): 21
confirmed, 1 refuted by design; 12 fixed there, 6 found fixed earlier, 3 resolved by TASK-144's decisions. [[TASK-630]] (done 2026-10-15) fixed the 18 findings TASK-161 and TASK-157
handed it (counted there) by rebuilding the tenant sync provider on the shared engine. All 22 of `data-sync` ([[TASK-157]], done 2026-10-15): 21 confirmed, 1
narrower; 15 fixed there plus the engine side of SH-M064 (and three unfiled engine defects), the rest handed to [[TASK-630]]. All 21 of `store-decorator-composition` ([[TASK-159]], done 2026-10-15): 20
confirmed, 1 narrower; 16 fixed there, `SH-M318` found already fixed, `SH-M321` waived, `SH-M327`/`SH-M328` spawned as
[[TASK-632]] (done 2026-10-16), `SH-M336` as [[TASK-631]]. All 16 of `repository-contract` ([[TASK-162]], done 2026-10-15): 16 confirmed;
13 fixed there, 3 found already fixed. All 18 of `tenant-isolation` ([[TASK-161]], done 2026-10-15): 18 confirmed;
3 fixed there, 2 found already fixed, `SH-M353` decided by [[TASK-328]], `SH-M338` owned by [[TASK-127]],
`SH-M342`–`SH-M352` spawned as [[TASK-630]]. All 12 of `specifications-and-paging` ([[TASK-171]], done 2026-10-15): 11
confirmed, 1 narrower; 9 fixed there, `SH-M295`, `SH-M297`, `SH-M299` owned by [[TASK-144]]. All 14 of `bulk-filter-operations` ([[TASK-170]], done 2026-10-15): 12
confirmed, 2 narrower; 9 fixed there, 3 found already fixed, `SH-M033` waived, `SH-M028` spawned as [[TASK-629]]. All 27 of `schema-index-and-ddl` ([[TASK-154]], done 2026-10-15): 27
confirmed; 19 fixed there, 3 found already fixed, `SH-M234` owned by [[TASK-560]], `SH-M245` spawned as [[TASK-627]],
`SH-M433` as [[TASK-628]]. All 29 of `filter-expression-translation` ([[TASK-153]], done 2026-10-15;
`SH-M128` earlier by [[TASK-559]]): 25 confirmed, 2 confirmed-narrower, 1 refuted (`SH-M137`); 18 fixed there, 6 found
already fixed by other tasks, `SH-M147` and `SH-M148` spawned as [[TASK-626]]. `SH-M311` and `SH-M315` of `store-crud-contract` ([[TASK-557]], done 2026-10-11): fixed. `SH-M313` and `SH-M314` of `store-crud-contract` ([[TASK-556]], done 2026-10-11): fixed; spawned [[TASK-567]]. `SH-M306` and `SH-M309` of `store-crud-contract` ([[TASK-555]], done 2026-10-11): fixed on every provider. All 3 of `core-model-contracts` ([[TASK-323]], done 2026-10-11): `SH-M422`–`SH-M424` fixed. `SH-M425` of `store-lazy-initialization` ([[TASK-324]], done 2026-10-11): fixed. All 3 of `unit-of-work-and-transactions` ([[TASK-325]], done 2026-10-11): `SH-M426`–`SH-M428` fixed. All 15 of `store-crud-contract` ([[TASK-163]], done 2026-10-11): 9 fixed
(`SH-M302`–`SH-M305`, `SH-M307`, `SH-M308`, `SH-M310`, `SH-M312`, `SH-M316`), 6 confirmed and spawned as fix tasks
under this story because each is a cross-provider contract decision: [[TASK-555]] (`SH-M306`, `SH-M309`),
[[TASK-556]] (`SH-M313`, `SH-M314`), [[TASK-557]] (`SH-M311`, `SH-M315`). 0 refuted; 1 confirmed-narrower
(`SH-M305`). ⚠ This line had read 0 while **10 other medium findings**
already carried a `Verdict:` line in the findings doc from other passes — recount from those lines, not from here.
The rest are unverified harvester claims. Per-finding detail is in
[`SPEC-HARVEST-FINDINGS-2026-07-30.md`](../SPEC-HARVEST-FINDINGS-2026-07-30.md) § Medium severity.

## User story

As a maintainer, I want the **medium**-severity spec-harvest findings triaged so the genuine defects among
them get fixed and the noise is refuted on the record rather than re-read every time.

## Scope

The 421 medium findings `SH-M001 … SH-M421`, spread across 22 areas. Medium is everything that is a real
behavioural defect but does not reach the high bar (no silent data loss, no cross-tenant leakage, no auth
bypass, no destructive op on the wrong rows).

## Tasks

**Decomposed 2026-08-09** by `/tasks intake --epic EPIC-014`, into **22 per-area triage tasks** —
[[TASK-151]] … [[TASK-172]], one per `### area:` section of the findings doc, each carrying that area's
explicit contiguous `SH-M` id list.

The earlier "extract on demand, one task per `SH-Mxxx`" policy is **superseded**, for two reasons:

- *A checklist line is filed, not scheduled.* Only `status: todo` tasks are ranked by `/tasks pick`, by the
  `Next up` snapshot, or by [[fix-next]]. On-demand extraction meant no picker could see any of these 421,
  and none had been extracted in the ten days since filing — the [[roadmap]] DV12 audit is what surfaced it.
- Per-finding tasks would have been the wrong grain anyway. Findings in one area share a spec, a source
  glob set, and frequently a root cause; the intake rule is that findings fixed in one edit are one task.

Per-finding extraction still happens — *inside* a per-area task, when triage confirms something too large to
fix there. That goes out via `/tasks spawn`, never as a ticked box with the work undone.

| Task | Area | Findings | Priority |
|---|---|---|---|
| [[TASK-151]] | `views-and-aggregation` | 36 (`SH-M377`–`SH-M412`) | P1 |
| [[TASK-152]] | `migrations` | 33 (`SH-M172`–`SH-M204`) | P1 |
| [[TASK-153]] | `filter-expression-translation` | 29 (`SH-M123`–`SH-M151`) | P1 |
| [[TASK-154]] | `schema-index-and-ddl` | 25 (`SH-M221`–`SH-M245`) | P1 |
| [[TASK-155]] | `event-bus-and-messaging` | 24 (`SH-M099`–`SH-M122`) | P2 |
| [[TASK-156]] | `validation-and-rules` | 22 (`SH-M355`–`SH-M376`) | P1 |
| [[TASK-157]] | `data-sync` | 21 (`SH-M049`–`SH-M069`) | P1 |
| [[TASK-158]] | `background-jobs` | 21 (`SH-M001`–`SH-M021`) | P2 |
| [[TASK-159]] | `store-decorator-composition` | 20 (`SH-M317`–`SH-M336`) | P1 |
| [[TASK-160]] | `llm-provider-and-agents` | 20 (`SH-M152`–`SH-M171`) | P2 |
| [[TASK-161]] | `tenant-isolation` | 18 (`SH-M337`–`SH-M354`) | P1 |
| [[TASK-162]] | `repository-contract` | 16 (`SH-M205`–`SH-M220`) | P1 |
| [[TASK-163]] | `store-crud-contract` | 15 (`SH-M302`–`SH-M316`) — **done**; 6 spawned → [[TASK-555]], [[TASK-556]], [[TASK-557]] | P1 |
| [[TASK-164]] | `settings-configuration-chain` | 15 (`SH-M275`–`SH-M289`) | P2 |
| [[TASK-165]] | `security-and-authorization` | 15 (`SH-M246`–`SH-M260`) | P1 |
| [[TASK-166]] | `entity-tagging` | 15 (`SH-M084`–`SH-M098`) | P2 |
| [[TASK-167]] | `serialization` | 14 (`SH-M261`–`SH-M274`) | P2 |
| [[TASK-168]] | `entity-localization` | 14 (`SH-M070`–`SH-M083`) | P2 |
| [[TASK-169]] | `caching` | 14 (`SH-M035`–`SH-M048`) | P2 |
| [[TASK-170]] | `bulk-filter-operations` | 13 (`SH-M022`–`SH-M034`) | P1 |
| [[TASK-171]] | `specifications-and-paging` | 12 (`SH-M290`–`SH-M301`) | P1 |
| [[TASK-172]] | `workflow-state-machine` | 9 (`SH-M413`–`SH-M421`) | P2 |

### ⚠ Three areas folded in on 2026-09-08 — and they are FIX tasks, not triage tasks

[[TASK-195]] rated, ID'd and folded the 16 findings recovered from the harvest's lost first-schema pass.
Three of those areas had **no per-area task at all** — the table above covers the 22 areas that had rated
findings, and these three are exactly the ones that did not. Every finding below was **hand-verified
against the code** during that rating pass, so the verdict is already in the findings doc and there is no
confirm-or-refute step: the work is the fix. That is the one way these differ from the 22 tasks above.

| Task | Area | Findings | Priority |
|---|---|---|---|
| [[TASK-325]] | `unit-of-work-and-transactions` | 3 (`SH-M426`–`SH-M428`) — **done**, all 3 fixed | **P1** |
| [[TASK-323]] | `core-model-contracts` | 3 (`SH-M422`–`SH-M424`) — **done**, all 3 fixed | P2 |
| [[TASK-324]] | `store-lazy-initialization` | 1 (`SH-M425`) — **done**, fixed | **P1** |

**Only 11 of the 16 recovered findings survived**: five were exact duplicates of findings already filed
under `store-crud-contract`, which globs the same `AbstractStore.cs` / `AbstractAsyncStore.cs` files. They
are cross-referenced in the findings doc's § *Coverage gaps*, not re-filed. Two of the five were known
before the pass; three were found by checking every recovered finding against the overlapping areas.


P1 marks the security-&-tenancy and correctness-&-invariants themes of the intake ladder; P2 the rest.
[[fix-next]] ranks by blast radius rather than by this field, so it is a tie-breaker, not the running order.

**These are unverified reviewer claims: confirm against the code before fixing.** The high-severity
verification rate (roughly a quarter imprecise, none outright refuted) is the prior to carry in here.

Three findings in [[TASK-170]] already have history — `SH-M022` and `SH-M023` were remediated by
[[TASK-110]] and [[TASK-109]], and `SH-M025` carries a stray verdict pasted from `SH-H003`. That task
records all three; don't re-triage them.

## Two findings already have verdicts — and one of them is mis-stamped

`SH-M022` and `SH-M025` are the only mediums carrying a `**Verdict:**` line, and **both verdict
paragraphs are the same text as `SH-H003`'s** (the ORDER BY injection verdict), pasted onto them:

- **`SH-M022` — the stamp is apt by luck.** It is the same call site as SH-H003
  (`DataBaseBulkStore.cs:44`) and the same root cause: the ORDER BY key is never resolved through
  `GetField().GetSelectName()`. So a `[NamedField("col")]`-remapped property emits ORDER BY on a
  nonexistent column, which `RunReaderCommand` swallows — **the read returns empty rather than throwing**.
  Folded into [[TASK-110]] because one fix closes both.
- **`SH-M025` — the stamp is simply wrong.** That finding is about `ReadCore` handing out a lazy iterator
  that holds an open `DbConnection` and `DbDataReader` outside the store. It has nothing to do with ORDER
  BY. **Treat SH-M025 as unverified** despite the CONFIRMED line, and strip the stray verdict when it is
  triaged.

Worth generalising: a copied verdict block is worse than no verdict, because it launders an unchecked
claim as a checked one. Any future `**Verdict:**` line should name the specific code it traced.

## Acceptance criteria

- [ ] Every medium finding is confirmed, narrowed, or refuted against the code
- [ ] Every confirmed medium is fixed with a regression test, or explicitly waived with a reason
- [ ] `SH-M025`'s stray CONFIRMED verdict is removed from the findings doc
- [ ] Any finding whose fix changes behaviour triggers a `/specs regen` of its area, with the spec diff
      reviewed

## Human test plan

N/A — this is a tracking story. Each extracted task carries its own plan.
