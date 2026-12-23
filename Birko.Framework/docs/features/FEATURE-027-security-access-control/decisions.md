---
id: FEATURE-027
created: 2026-12-23
---

# Security: access control — Decisions

> The decision ledger for stakeholders. Every idea-branch is a row with exactly one **state**. Rows are never deleted — `removed` is a state, not a deletion — so the ledger stays auditable.

## Decisions

| ID | Decision | State | Rationale | Date | By | → Tasks |
|----|----------|-------|-----------|------|----|---------|
| D1 | Per-resource access grants and invitations ([[STORY-062]]) | approved | Backfilled: decomposed into tracked work, so the scope decision was taken. All its tasks are `done`. | 2026-12-23 | ai | [[TASK-588]], [[TASK-589]], [[TASK-590]], [[TASK-593]], [[TASK-594]], [[TASK-654]] |
| D2 | Login sessions: one per device, revocable one at a time (filed on the epic) | approved | Backfilled: decomposed into tracked work, so the scope decision was taken. All its tasks are `done`. | 2026-12-23 | ai | [[TASK-805]] |
| D3 | One trusted-proxy list for forwarded client addresses (filed on the epic) | approved | Backfilled: decomposed into tracked work, so the scope decision was taken. All its tasks are `done`. | 2026-12-23 | ai | [[TASK-829]], [[TASK-830]], [[TASK-831]] |

**States:** `proposed` (fresh from grill, awaiting decision) · `approved` (build it) · `deferred` (not now — note unblock condition) · `changed` (approved but altered — record the delta) · `removed` (rejected / out of scope).

Only `approved` and `changed` rows generate tasks at `/feature decompose`. No row is terminal: a `deferred`/`removed` decision overturned by later evidence (incl. production feedback) is **reopened** by adding a *new* `proposed` row that links the superseded one — the old row is never deleted.

## History log

> Append-only. Every state change gets a dated line with the reason — this is the "why it changed", not just the current value.

- 2026-12-23 — **Ledger opened by backfill**, not by a `/feature new` interview, at the user's choice ("3 backfilled
  features", over accepting the epics as task-only): [EPIC-020](../../../tasks/EPIC-020-security-access-control/EPIC.md) had 10 tasks, all `done`, and no feature,
  so stakeholders could not see this capability (`/roadmap` DV5). Each row is a story or a group of tasks filed on the
  epic, worded from the tasks themselves; `By` is `ai` because the rows are inferred from tracked work, not decided now.
- 2026-12-23 — **Signed off on creation (the user's decision).** Every task was already closed with its own tests.
  Each task was closed with its own automated tests. TASK-805's two-device check was **not run**: Symbio checked a token refresh on one browser (its TASK-1035), not two devices at once; recorded at sign-off.
