---
id: FEATURE-028
created: 2026-12-23
owner: ai
# status: idea | review (built, sign-off pending) | done | dropped | superseded
status: done
---

# Entity localization: catalogues in several languages

> Stakeholder-readable. Backfilled on 2026-12-23 from [EPIC-021](../../../tasks/EPIC-021-entity-localization-for-catalogues/EPIC.md), [EPIC-022](../../../tasks/EPIC-022-entity-localization-on-document-stores/EPIC.md), whose work was tracked only in `tasks/` (the
> [[roadmap]] DV5 finding). **Nothing here is reconstructed narrative**: the Problem section is the epic's own "Area of
> concern" text, and each decision row is one of its real stories or groups of tasks. See [decisions.md](decisions.md)
> § History log for what this backfill does and does not claim.

**In one sentence:** A product catalogue can hold each field in several languages, with per-language web addresses and a default language, reliably under load; first on the SQL databases, then on the document databases.

## Problem

`Birko.Data.Localization` stores per-language values of an entity's fields in one translation table
(`EntityTranslationModel`: `EntityGuid`, `EntityType`, `FieldName`, `Culture`, `Value`) and swaps them in through store
wrappers driven by an ambient culture (`IEntityLocalizationContext`). Its write path is sound — a non-default-culture
update keeps the base columns (integrity tests) — and 122 tests cover it. No consumer used it until now.

Prompted 2026-10-19 by **Symbio**: its first storefront (FlowerFur) launches with an English catalogue, per-language
slugs and a Czech default (Symbio STORY-081, its TASK-770 row 20; the user chose to build it the framework way). Read
against that need in source, the project has four gaps:

1. **N+1 on list reads** — `LocalizeAllAsync` localizes one entity at a time (one translation query each).
2. **Filters on a translated field run in memory, across every scope** — `ResolveMatchingGuidsAsync` reads every
   translation of `(EntityType, FieldName, Culture)` and matches the value in memory; an entity with no translation in
   that culture never matches, even on its base value. A slug lookup per request is the worst case.
3. **No integrity key and no scoping** — no unique key on `(EntityGuid, EntityType, FieldName, Culture)`, writes are
   read-then-write per field, and the model is a plain `AbstractModel`, so a multi-tenant consumer cannot scope or purge
   translations with its tenant machinery.
4. **Only an ambient-culture surface** — code that needs a given language explicitly, all languages of one entity (an
   editor), a value lookup (slug → entity) or a uniqueness check has nothing to call.

The open spec-harvest findings on this project (TASK-168, 14 medium; TASK-194, low) are triaged first, so the work
below does not build on known defects.

[[EPIC-021]] made `Birko.Data.Localization` fit real catalogues, but several of its guarantees landed only on SQL:
- the unique four-part key, which turns a race into a retried update (TASK-680/684);
- the entity-and-translations transaction (TASK-683);
- the `ValueHash` index (TASK-681);
- PostgreSQL's in-place retry (TASK-694).

The generic parts work on every provider: batched reads and writes (TASK-679/690), the base-value fallback, and
chunking (TASK-686).

Read from source on 2026-10-20, not measured:
- On JSON, XML, InMemory, RavenDB, Cosmos DB and ElasticSearch nothing refuses a second translation row for the same
  key, so two writers can create duplicates and the upsert's retry never fires. RavenDB, Cosmos DB and ElasticSearch
  index managers refuse a unique index outright.
- MongoDB can hold a unique index and already translates a duplicate key into `StoreUniqueViolationException`, but
  nothing declares the index.
- MongoDB, RavenDB and Cosmos DB have units of work, but no localized write boundary uses them.
- The 500-GUID chunk budget was sized to SQL Server's parameter limit. It is unmeasured against ElasticSearch `terms`,
  Cosmos `IN` and RavenDB query limits.

Filed at the user's request, 2026-10-20 (all four follow-ups chosen).

## Prototype

**N/A** — backfilled after the work shipped; nothing was prototyped, and inventing a prototype decision now would
misrepresent the record.
