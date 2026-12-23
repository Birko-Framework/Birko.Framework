---
id: FEATURE-028
created: 2026-12-23
---

# Entity localization: catalogues in several languages — Decisions

> The decision ledger for stakeholders. Every idea-branch is a row with exactly one **state**. Rows are never deleted — `removed` is a state, not a deletion — so the ledger stays auditable.

## Decisions

| ID | Decision | State | Rationale | Date | By | → Tasks |
|----|----------|-------|-----------|------|----|---------|
| D1 | Make Birko.Data.Localization fit real catalogues, on SQL ([[EPIC-021]]) | approved | Backfilled: decomposed into tracked work, so the scope decision was taken. All its tasks are `done`. | 2026-12-23 | ai | [[TASK-679]], [[TASK-680]], [[TASK-681]], [[TASK-682]], [[TASK-683]], [[TASK-684]], [[TASK-686]], [[TASK-690]], [[TASK-691]], [[TASK-766]], [[TASK-767]] |
| D2 | Carry its guarantees to the non-SQL providers ([[EPIC-022]]) | approved | Backfilled: decomposed into tracked work, so the scope decision was taken. All its tasks are `done`. | 2026-12-23 | ai | [[TASK-698]], [[TASK-699]], [[TASK-700]], [[TASK-701]], [[TASK-702]], [[TASK-703]], [[TASK-704]] |

**States:** `proposed` (fresh from grill, awaiting decision) · `approved` (build it) · `deferred` (not now — note unblock condition) · `changed` (approved but altered — record the delta) · `removed` (rejected / out of scope).

Only `approved` and `changed` rows generate tasks at `/feature decompose`. No row is terminal: a `deferred`/`removed` decision overturned by later evidence (incl. production feedback) is **reopened** by adding a *new* `proposed` row that links the superseded one — the old row is never deleted.

## History log

> Append-only. Every state change gets a dated line with the reason — this is the "why it changed", not just the current value.

- 2026-12-23 — **Ledger opened by backfill**, not by a `/feature new` interview, at the user's choice ("3 backfilled
  features", over accepting the epics as task-only): [EPIC-021](../../../tasks/EPIC-021-entity-localization-for-catalogues/EPIC.md), [EPIC-022](../../../tasks/EPIC-022-entity-localization-on-document-stores/EPIC.md) had 18 tasks, all `done`, and no feature,
  so stakeholders could not see this capability (`/roadmap` DV5). Each row is a story or a group of tasks filed on the
  epic, worded from the tasks themselves; `By` is `ai` because the rows are inferred from tracked work, not decided now.
- 2026-12-23 — **Signed off on creation (the user's decision).** Every task was already closed with its own tests.
  Each task was closed with its own automated tests; Symbio, the first consumer (its STORY-081, the FlowerFur storefront), runs on it.
