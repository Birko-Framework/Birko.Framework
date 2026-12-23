---
id: FEATURE-011
created: 2026-05-28
---

# Birko.Framework — Test coverage gaps — Decisions

> The decision ledger for stakeholders. Every idea-branch is a row with exactly one **state**. Rows are never deleted — `removed` is a state, not a deletion — so the ledger stays auditable.

## Decisions

| ID | Decision | State | Rationale | Date | By | → Tasks |
|----|----------|-------|-----------|------|----|---------|
| D1 | Redis-dependent tests ([[STORY-021]]) | approved | Backfilled: decomposed into tracked work, so the scope decision was taken. Story is `planned`. | 2026-05-28 | ai | [[TASK-029]], [[TASK-030]] |
| D2 | Phase 4 lower-priority tests ([[STORY-022]]) | approved | Backfilled: decomposed into tracked work, so the scope decision was taken. Story is `planned`. | 2026-05-28 | ai | [[TASK-031]], [[TASK-032]], [[TASK-033]] |
| D3 | Review filter-parser behaviour on live document databases ([[STORY-047]]) | approved | Backfilled: decomposed into tracked work, so the scope decision was taken. Story is `planned`. | 2026-07-18 | ai | [[TASK-060]] |
| D4 | Work tracked directly on the epic, outside any story | approved | Backfilled: these tasks exist and are tracked, so the scope decision was taken. | 2026-05-28 | ai | [[TASK-052]], [[TASK-479]], [[TASK-480]], [[TASK-481]], [[TASK-482]], [[TASK-657]], [[TASK-991]], [[TASK-1030]] |
| D5 | Birko.Web's unit tests run on Node's built-in runner (`node --test` + `node:assert`), not vitest; only the Playground's pure-logic assertions move beside the code | approved | Measured 2026-12-23: nothing in the repos uses vitest or jest; Symbio's SSG tests already use `node:assert`; Birko.Web has no dependencies and stays so (a ~10-line resolve hook maps the `.js` imports to the `.ts` sources). Core's router/state/http/storage/pwa/diff/i18n and Shell's permissions/routes load in plain Node; components and IndexedDB code stay in the browser smokes, which CI already runs on every push (TASK-674). | 2026-12-23 | the user | [[TASK-052]] |

**States:** `proposed` (fresh from grill, awaiting decision) · `approved` (build it) · `deferred` (not now — note unblock condition) · `changed` (approved but altered — record the delta) · `removed` (rejected / out of scope).

Only `approved` and `changed` rows generate tasks at `/feature decompose`. No row is terminal: a `deferred`/`removed` decision overturned by later evidence (incl. production feedback) is **reopened** by adding a *new* `proposed` row that links the superseded one — the old row is never deleted.

## History log

> Append-only. Every state change gets a dated line with the reason — this is the "why it changed", not just the current value.

- 2026-08-01 — **Ledger opened by backfill**, not by a `/feature new` interview. This feature was created to
  close the [[roadmap]] DV5 gap: `EPIC-011` had been tracked in `tasks/` since 2026-05-28 while this repo's
  `CLAUDE.md` committed to a family-wide `docs/features/` tree that did not exist.
- 2026-08-01 — What the rows above **do** claim: each names a real story or a real set of epic-direct tasks,
  and `→ Tasks` lists task IDs that exist. `Date` is the story's/epic's own `created`; `By` is the epic's
  recorded `owner`. State is `approved` because the work was decomposed and tracked — decomposition is
  the observable decision.
- 2026-08-01 — What they **do not** claim: no rationale text, alternative, or rejected option has been
  reconstructed. Where a real dated decision with reasoning exists it lives in `CHANGELOG.md` or
  `CLAUDE.md` § Recent Updates, which remain the authority for *why*. Rows carry no invented `deferred`
  or `removed` history, so the absence of such rows means "not recorded", not "never considered".
