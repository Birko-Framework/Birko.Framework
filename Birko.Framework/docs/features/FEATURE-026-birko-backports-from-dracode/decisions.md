---
id: FEATURE-026
created: 2026-12-23
---

# Birko framework backports from DraCode — Decisions

> The decision ledger for stakeholders. Every idea-branch is a row with exactly one **state**. Rows are never deleted — `removed` is a state, not a deletion — so the ledger stays auditable.

## Decisions

| ID | Decision | State | Rationale | Date | By | → Tasks |
|----|----------|-------|-----------|------|----|---------|
| D1 | Security / OAuth backports ([[STORY-058]]) | approved | Backfilled: decomposed into tracked work, so the scope decision was taken. All its tasks are `done`. | 2026-12-23 | ai | [[TASK-517]], [[TASK-518]], [[TASK-519]], [[TASK-520]], [[TASK-521]], [[TASK-522]], [[TASK-678]], [[TASK-687]] |
| D2 | Web backports ([[STORY-059]]) | approved | Backfilled: decomposed into tracked work, so the scope decision was taken. All its tasks are `done`. | 2026-12-23 | ai | [[TASK-523]], [[TASK-524]], [[TASK-525]], [[TASK-526]] |
| D3 | KoboldLair agent-runtime and data backports ([[STORY-060]]) | approved | Backfilled: decomposed into tracked work, so the scope decision was taken. All its tasks are `done`. | 2026-12-23 | ai | [[TASK-527]], [[TASK-528]], [[TASK-529]], [[TASK-530]], [[TASK-531]], [[TASK-532]], [[TASK-533]], [[TASK-534]], [[TASK-535]], [[TASK-544]], [[TASK-546]], [[TASK-554]], [[TASK-1033]], [[TASK-1100]], [[TASK-1101]], [[TASK-1102]], [[TASK-1103]], [[TASK-1104]], [[TASK-1105]], [[TASK-1106]], [[TASK-1107]] |
| D4 | KoboldLair server backports ([[STORY-061]]) | approved | Backfilled: decomposed into tracked work, so the scope decision was taken. All its tasks are `done`. | 2026-12-23 | ai | [[TASK-536]], [[TASK-537]], [[TASK-538]], [[TASK-539]], [[TASK-540]], [[TASK-541]], [[TASK-542]], [[TASK-569]], [[TASK-1035]] |
| D5 | Store-factory and backend gaps the adoption needed (filed on the epic) | approved | Backfilled: decomposed into tracked work, so the scope decision was taken. All its tasks are `done`. | 2026-12-23 | ai | [[TASK-988]], [[TASK-990]], [[TASK-1001]], [[TASK-1013]], [[TASK-1023]], [[TASK-1024]], [[TASK-995]], [[TASK-1000]], [[TASK-996]], [[TASK-997]], [[TASK-998]], [[TASK-999]] |
| D6 | AI-provider usage accounting fixes (filed on the epic) | approved | Backfilled: decomposed into tracked work, so the scope decision was taken. All its tasks are `done`. | 2026-12-23 | ai | [[TASK-984]], [[TASK-987]], [[TASK-1098]] |

**States:** `proposed` (fresh from grill, awaiting decision) · `approved` (build it) · `deferred` (not now — note unblock condition) · `changed` (approved but altered — record the delta) · `removed` (rejected / out of scope).

Only `approved` and `changed` rows generate tasks at `/feature decompose`. No row is terminal: a `deferred`/`removed` decision overturned by later evidence (incl. production feedback) is **reopened** by adding a *new* `proposed` row that links the superseded one — the old row is never deleted.

## History log

> Append-only. Every state change gets a dated line with the reason — this is the "why it changed", not just the current value.

- 2026-12-23 — **Ledger opened by backfill**, not by a `/feature new` interview, at the user's choice ("3 backfilled
  features", over accepting the epics as task-only): [EPIC-019](../../../tasks/EPIC-019-birko-backports-from-dracode/EPIC.md) had 57 tasks, all `done`, and no feature,
  so stakeholders could not see this capability (`/roadmap` DV5). Each row is a story or a group of tasks filed on the
  epic, worded from the tasks themselves; `By` is `ai` because the rows are inferred from tracked work, not decided now.
- 2026-12-23 — **Signed off on creation (the user's decision).** Every task was already closed with its own tests.
  Each task was closed with its own automated tests, and DraCode adopted each upstream version in its own tracker (its EPIC-018).
