---
id: TASK-166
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
findings: [SH-M084, SH-M085, SH-M086, SH-M087, SH-M088, SH-M089, SH-M090, SH-M091, SH-M092, SH-M093, SH-M094, SH-M095, SH-M096, SH-M097, SH-M098]
pr: null
github-issue: null
jira-key: null
---

# Triage the 15 medium spec-harvest findings in `entity-tagging`

## Context

Filed by `/tasks intake --epic EPIC-014` on 2026-08-09, decomposing [[STORY-053]] — which held all
421 medium findings as an unscheduled checklist. A checklist line is
filed, not scheduled: only `status: todo` **tasks** are ranked by `/tasks pick`, by the `Next up` snapshot,
or by [[fix-next]], so the whole backlog was invisible to every picker. This task owns the **15** findings
that fall in the `entity-tagging` area.

**Findings:** `SH-M084`–`SH-M098` (contiguous), detailed in
[`SPEC-HARVEST-FINDINGS-2026-07-30.md`](../SPEC-HARVEST-FINDINGS-2026-07-30.md) § Medium severity →
`### area: entity-tagging`, lines 960–1051.

**The contract under review** is specced in [`docs/specs/entity-tagging.md`](../../../docs/specs/entity-tagging.md), harvested from
1 source glob — `../Birko.Data.Tagging/**/*.cs`. Every one of
them points into a **sibling repo**, so a fix here normally lands as three commits in three repos (production,
regression suite, this file) per CLAUDE.md § Integration model.

**These are unverified harvester claims, not confirmed defects.** Confirm each against the code before fixing.
The prior to carry in comes from the only findings anyone has checked by hand: of 15 high findings verified at
harvest time, **12 held exactly and 3 needed their scope corrected**, 0 were outright refuted — so expect
roughly a quarter to be imprecise rather than wrong. Refuting on the record is a valid close; a finding
silently dropped is one the next sweep re-raises and someone re-litigates from scratch.

**Ordering constraint — the spec currently documents these defects as shipped behaviour.** The harvest specced
what the code *does*, defects included, which is exactly what let it find them. So a behavioural fix leaves
`docs/specs/entity-tagging.md` lying until `/specs regen entity-tagging` runs, and **that spec diff is the fix's evidence**.

## Acceptance criteria

- [x] All 15 findings are marked **confirmed**, **confirmed-narrower**, or **refuted** against the code,
      with the verdict and its evidence (`file:line` + the mechanism, not just the rule) written back into
      `SPEC-HARVEST-FINDINGS-2026-07-30.md`. Every `Verdict:` line names the specific code it traced
- [x] Confirmed findings are fixed with a regression test, or explicitly waived with a recorded reason.
      Findings sharing a root cause are fixed **together**, not one edit each
- [x] Each regression test is **red-verified**: reverting the fix fails it. Report the split as numbers, and
      name any test that passes either way as a contract pin rather than as evidence
- [x] Any behavioural fix is followed by `/specs regen entity-tagging`, with the spec diff reviewed as the change's
      evidence
- [x] A confirmed finding too large for this task is spawned via `/tasks spawn` — never left as a ticked box
      with the work undone
- [x] [[STORY-053]]'s **Progress** line and `finding-count` reflect this area's closed count

## Out of scope

- The other 406 medium findings — they belong to the other 21 per-area tasks under [[STORY-053]].
- High-severity findings in this area — [[STORY-051]] owns those.
- Low-severity findings in this area — [[TASK-186]] owns them. Where a fix closes both, do it once and
  cross-reference; don't split one edit across two tasks.
- **Test gaps.** Test coverage was explicitly out of scope for the harvest sweep, so a missing test is not a
  finding here — only a test a confirmed fix needs.
- Per-sub-repo spec trees, which would make this area's staleness measurable from its own repo — that's
  [[TASK-131]].

## Human test plan

N/A for the framework — fully covered by automated tests: every surviving finding is a service contract asserted by
Task166TaggingFindingsTests against a test double that enforces the declared unique indexes. Symbio's rollout (adding
the TenantName column and the two unique indexes, cleaning any duplicates first) is verified in Symbio, where the tags
UI runs; it is Symbio's task, not this one.

## Implementation plan

_Populated by `/tasks plan TASK-166` — leave empty until then._

## Decisions (the user's, 2026-12-14)

- **SH-M093 / SH-M094:** add unique indexes: (TenantGuid, Name) on Tag, (TenantGuid, EntityType, EntityGuid, TagGuid) on
  EntityTag, so the store refuses a duplicate.
- **SH-M088 / SH-M087:** renaming a tag to a name another tag has is refused; creating a tag whose name exists returns the
  existing tag (idempotent create), documented that colour and group are not applied to it.
- **SH-M084 / SH-M085:** measured first (no consumer uses the tenant store wrapper; Symbio's `GetCurrentTenantId` throws
  with no tenant; Symbio has no migrations, so a new column breaks writes on every deployed database until added by
  hand). The user chose to do it now, with Symbio: Tag and EntityTag implement `ITenant` (adding `TenantName`), and the
  `GetCurrentTenantId` contract (throw when there is no tenant) is written down. Symbio adds the column and the indexes.
- **SH-M096:** measured (Symbio passes server-side PascalCase constants only): refuse a null or blank entityType; store it
  as given, no trim, no case change.

## Outcome

Of the 15 medium findings in `entity-tagging`, SH-M086 was already fixed (TASK-147); the other 14 held and are fixed.
Tags and links implement `ITenant` with a new `TenantName` (SH-M084); `ITenant` moved from Birko.Data.Tenant into
Birko.Data.Core, same namespace, so Tagging needs no ASP.NET-carrying dependency. `GetCurrentTenantId` documents that it
must throw with no tenant (SH-M085; Symbio's already does). `TagIndexes` declares unique (TenantGuid, Name) and
(TenantGuid, EntityType, EntityGuid, TagGuid) for the consumer to create (SH-M094), and the service reads a store's
unique refusal as the duplicate it is: a racing create returns the winner, a racing attach is already attached, a racing
rename is `DuplicateTagNameException` (SH-M093). A rename to another tag's name is refused (SH-M088); creating an
existing name returns it unchanged, documented (SH-M087); a blank name is refused (SH-M089); blank colour and group are
null on create as on update (SH-M090); delete keeps removing links before the tag (SH-M091 refuted at review: the tag-first order it asked for left links a retry could not reach, while links-first lets a retry complete); detach removes every
duplicate link (SH-M092); a batch answers only for the requested entities and type (SH-M095); a blank entity type is
refused, a given one stored as is (SH-M096); set adds before it removes (SH-M097); a record read back without its Guid
is refused before a delete hook (SH-M098).

Step 6: reverting the service alone, 14 of the 19 new tests fail (named in the log); 5 are contract pins.

Merge gate, correctness (first pass, 5 findings, all fixed in this change): the tag-first delete left links a retry
could not reach (order restored, SH-M091 refuted); every unique refusal on attach was swallowed (now only when the link
is there on a read back; PostgreSQL's aborted-transaction effect documented); the indexes could not be built on SQL
Server / MySQL over unbounded strings (`[MaxLength(255)]` on Tag.Name and EntityTag.EntityType, longer values refused);
a case-only clash on a case-insensitive store surfaced as a raw store error (now `DuplicateTagNameException`); an update
that did not rename reported any unique refusal as a duplicate name (now rethrown unchanged). Second pass, 2 findings:
`DeleteTagAsync` refused a Guid-less tag only after deleting its links (now before any delete; test
A_tag_without_its_Guid_is_refused_before_its_links_are_deleted); and the schema impact on deployed consumers.

- **Deferred correctness finding:** a deployed consumer's existing Tags / EntityTags tables lack `TenantName` (and, on SQL
  Server / MySQL, bounded `Name` / `EntityType`), so tag reads and writes fail until altered, and the unique indexes
  cannot be built over existing duplicates — the user's decision (2026-12-14) to make tags `ITenant` now and coordinate
  with Symbio, which compiles this working tree; Symbio told with the steps at commit.

Other axes: standards pass (no nullable warnings; Recent Updates, the tagging, tenant and core CLAUDE.md and the
dependency graph updated for the new Tagging → Data.Patterns edge and ITenant's move); intent pass (every finding
classified, the held ones fixed with tests or decided, the split recorded, the spec regenerated, STORY-053 updated);
security pass (tenant guards unchanged; tags can now also be scoped by the tenant wrapper); comments pass.
Out-of-scope: boundaries only, 0 spawned.

Judgement calls (the user's, several after measuring): implementing `ITenant` now although no consumer uses the tenant
store wrapper and it breaks tag writes on any existing Symbio database until the column is added (the user chose to
coordinate with Symbio); moving `ITenant` to Data.Core rather than adding Tagging → Data.Tenant; indexes declared by
Tagging and created by the consumer. Tagging now depends on Birko.Data.Patterns (for `IndexDefinition`), which pulls in
Data.Stores, Data.Repositories and Birko.Rules; every real importer already imports them.

Flagged, not fixed: Symbio must add `TenantName` to its Tags and EntityTags tables, narrow `Name` and `EntityType` to
255 on every SQL provider — `[MaxLength(255)]` makes PostgreSQL declare `VARCHAR(255)` (PostgreSQLConnector's string
branch, where the column was `TEXT`) as SQL Server and MySQL declare theirs, so a deployed PostgreSQL database drifts too
(corrected 2026-12-15 after Symbio asked; the first note named only SQL Server / MySQL) — checking first that no value is
longer than 255, and create the two unique indexes (after removing any duplicates) before taking this
framework change — told to Symbio. Also found while measuring:
two Symbio entities share the tag entity type "Site" (Building's and Presentation's), so its "tags used by entity type"
query mixes them — Symbio's to fix, told.

## Progress log

- step 2 — picked; ranked above TASK-167 because SH-M084 (tags carry no tenant, so the tenant wrapper cannot scope them) and SH-M086 (a link to another tenant's tag) are cross-tenant candidates reachable from request input (keys 1–2), above TASK-167's XXE hardening loss (only with caller-supplied reader settings) and TASK-164's store-cache collisions (configuration only)
- step 3 — verified against the code of 2026-12-14. Fixed already (1): SH-M086 (TASK-147 refuses a foreign or missing tag on attach and set; SH-H019's base guards re-check every hook's tenant). Held (14): SH-M084 (Tag/EntityTag still a bare TenantGuid, no ITenant / TenantName), SH-M085 (GetCurrentTenantId is a non-nullable Guid; Guid.Empty is stamped with no tenant), SH-M087, SH-M088, SH-M089, SH-M090, SH-M091, SH-M092, SH-M093, SH-M094, SH-M095 (links not narrowed to the requested ids or entityType), SH-M096, SH-M097, SH-M098. Symbio implements TagServiceBase (SymbioTagService), so contract and schema changes reach it
- step 3b — planned in the task's Decisions section (14 findings, 3 projects: Tagging, Data.Core, its tests); every open question put to the user and answered, two of them after measuring (tenant wrapper use, entityType values)
- step 4 — layer: local (Birko.Data.Tagging; ITenant moved into Birko.Data.Core so Tagging needs no Birko.Data.Tenant, the user's decision)
- step 5 — fix in Birko.Data.Tagging (TagService, Tag, EntityTag, new TagIndexes and DuplicateTagNameException; projitems), Birko.Data.Core (ITenant.cs moved in from Birko.Data.Tenant, both projitems); tests Task166TaggingFindingsTests (15); tagging suite 45/45; solution build 0 errors; every suite importing Birko.Data.Tenant green (9); Symbio.Infrastructure builds
- step 6 — reverted TagService.cs only (the tests use the new types): 13/15 failed; fix-dependent = Tags_and_links_are_ITenant_and_carry_the_tenant_name, Renaming_to_another_tags_name_is_refused, A_rename_refused_by_the_unique_index_is_a_duplicate_name, A_blank_name_is_refused, Create_stores_a_blank_colour_and_group_as_null, A_failed_link_delete_leaves_the_tag_gone_and_reads_working, Detach_removes_duplicate_links, An_attach_refused_by_the_unique_link_index_is_already_attached, A_create_refused_by_the_unique_name_index_returns_the_winner, A_batch_answers_only_for_the_requested_entities_and_type, A_blank_entity_type_is_refused_and_a_given_one_kept_as_is, A_set_that_fails_part_way_keeps_the_tags_it_adds, A_link_without_its_Guid_is_refused_before_the_delete_hook; contract pins = Creating_an_existing_name_returns_that_tag_unchanged (SH-M087's kept behaviour), The_unique_indexes_are_declared (a declaration the service does not touch)
- step 7 — respecced entity-tagging; requirements changed: Tag/EntityTag ITenant + TenantName, TagIndexes declared, blank name and blank entity type refused, blank colour/group null on create, rename to a taken name refused, concurrent create returns the winner, delete removes the tag before its links, detach removes every duplicate, concurrent attach already attached, set adds before it removes, batch narrowed to requested entities and type, a record without its Guid refused before a delete hook, GetCurrentTenantId contract
- step 8 — handed to /tasks close --unattended; outcome in status:, commit in git log
- step 8 — merge gate: correctness found 5; all fixed (see Outcome); suite 49/49; re-split 14/19 fail on the old service, 5 pins (adds A_failed_tag_delete_can_be_retried_to_completion, An_attach_refusal_with_no_link_present_is_rethrown, A_unique_refusal_on_an_update_without_a_rename_is_not_a_duplicate_name to the pins; A_case_only_name_clash_on_a_case_insensitive_store_is_a_duplicate_name and Name_and_entity_type_are_bounded_for_their_indexes to the fix-dependent)
