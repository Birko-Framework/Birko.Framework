---
id: FEATURE-025
created: 2026-12-12
---

# Event sourcing: record what changed and why, not only the whole record — Decisions

> The decision ledger for stakeholders. Every idea-branch is a row with exactly one **state**. Rows are never deleted — `removed` is a state, not a deletion — so the ledger stays auditable.

## Decisions

| ID | Decision | State | Rationale | Date | By | → Tasks |
|----|----------|-------|-----------|------|----|---------|
| D1 | Each store chooses what an update holds: the whole record (today, the default) or only what changed. Separately, a change can carry a named cause | approved | The user asked whether this meant three modes (whole, changes, method name). A cause says why but not what, so it travels with the event instead of replacing it; the user agreed to one switch plus an optional cause | 2026-12-12 | owner | [[TASK-1084]], [[TASK-1088]] |
| D2 | A record is rebuilt from its history by applying the changes in order on top of the first full record, with a full copy written every 100 updates | approved | Keeps rebuilding working in change mode, and fast for long-lived records | 2026-12-12 | owner | [[TASK-1085]] |
| D3 | In change mode, a single update reads the stored record first to know the "before"; an update of many records by condition copies them before applying the change | approved | The only reliable source of the old values; the extra read happens in change mode only | 2026-12-12 | owner | [[TASK-1084]] |
| D4 | Bookkeeping fields (version, created and updated times) never count as a change | approved | They change on every save, so a change list would never be empty | 2026-12-12 | owner | [[TASK-1081]] |
| D5 | The framework records generic changes; turning them into FinStat's 98 notices ("name changed") is FinStat's own rule over the changes | approved | Keeps one product's vocabulary out of the framework | 2026-12-12 | owner | [[TASK-1089]] |
| D6 | A change lists each changed field with old and new value, following nested parts field by field; list items are matched by their identity (or a field marked as the key) as added, removed or changed; plain-value lists as values added or removed (or whole when order matters); lists of items with no identity are recorded whole | approved | The user asked whether deep changes can be solved: matching by identity, not position, keeps an inserted item from looking like every later item changed | 2026-12-12 | owner | [[TASK-1081]] |
| D7 | Each event says whether it holds a whole record, a change or a periodic full copy; an event with no such note is a whole record | approved | One history can mix kinds when a store switches mode, and every event written so far still reads correctly | 2026-12-12 | owner | [[TASK-1082]], [[TASK-1088]] |
| D8 | Code names a cause around a block of work ("RPO import, batch 42, filing X") and every change inside it carries it, with no need to pass it to each save; operations sent as commands are named after the command automatically; the innermost cause wins | approved | The user asked for a simple explanation and agreed: neither hand-written code nor command users have to thread the cause through every call | 2026-12-12 | owner | [[TASK-1086]], [[TASK-1087]] |
| D9 | Only command details marked for recording are kept. On a record, a field can be left out of every event, or recorded only as "changed" without its values (e.g. a password); the same lists can be given when wrapping a store whose record cannot be marked | approved | Nothing leaks by default; the user asked that filtering be per record type, set on the wrapped store | 2026-12-12 | owner | [[TASK-1083]], [[TASK-1087]] |
| D10 | An update that changes nothing adds no event and does not move the record's version; the record is still saved | approved | A re-import of unchanged data adds nothing, and the history has no gaps | 2026-12-12 | owner | [[TASK-1084]] |
| D11 | With a cause, the event is named after it ("RPO import", "change name") and notes whether it was a create, update or delete; without one, events keep today's names (created, updated, deleted) | approved | Readers see typed events directly, while rebuilding still knows the operation; existing readers are unchanged | 2026-12-12 | owner | [[TASK-1082]], [[TASK-1086]] |
| D12 | A history that records only which operation was called, instead of what changed | removed | Proposed by the user as a third mode and argued against: it cannot show what changed, and rebuilding would re-run code that may since have changed. The user agreed to fold the operation's name into D8 / D11 instead | 2026-12-12 | owner | — |
| D13 | Undo: reverse everything one cause did (e.g. one import batch), newest change first, putting old values back, deleting what it created and recreating what it deleted; a field changed again since is left alone and reported as a conflict; the reversal is recorded under its own cause. Also: restore a record to an earlier version. Build after D1–D11 have shipped | approved | Asked by the user after the grill: how would reversing an action work? Changes keep their old values, so a reversal is a new change, never an edit of history. Fields left out or recorded only as "changed" (D9) cannot be restored. The user chose to record it now and build it after the change mode and cause, which it builds on (D2, D6, D8) | 2026-12-12 | owner | [[TASK-1163]], [[TASK-1164]], [[TASK-1165]], [[TASK-1166]] |
| D14 | Subscribers of the event bus receive each event as stored, with typed readers: what it holds (whole record, change or full copy), the operation and the cause, and a reader for the change or for the record; the bridge does not attach the whole record to a change | approved | Asked at TASK-1088 with a recommendation; attaching the record would cost a history read and a bigger message on every publish, and a subscriber that needs the whole state can rebuild it. Subscribers of a store that keeps whole records see no change | 2026-12-29 | owner | [[TASK-1088]] |

_`Date` and `By` stay `—` until `/feature decide` stamps a verdict — they record **when/who decided**, not when the row was created (creation is in the History log)._

**States:** `proposed` (fresh from grill, awaiting decision) · `approved` (build it) · `deferred` (not now — note unblock condition) · `changed` (approved but altered — record the delta) · `removed` (rejected / out of scope).

Only `approved` and `changed` rows generate tasks at `/feature decompose`. No row is terminal: a `deferred`/`removed` decision overturned by later evidence (incl. production feedback) is **reopened** by adding a *new* `proposed` row that links the superseded one — the old row is never deleted.

## History log

> Append-only. Every state change gets a dated line with the reason — this is the "why it changed", not just the current value.

- 2026-12-12 — feature created; decisions seeded as `proposed` from the grill-me interview (the user agreed to every recommendation, after asking about the third mode, deep changes, and the cause; D12 records the third mode the user first proposed).
- 2026-12-12 — D13 (undo by cause, restore to a version) added as `proposed` after the grill, on the user's question how a reversal would work; the user chose to build it after D1–D11.
- 2026-12-12 — D1–D11 proposed → approved, D13 proposed → approved (to be decomposed after D1–D11 have shipped), D12 proposed → removed (an operation-name-only history; its name is carried by D8 / D11 instead), per the owner.
- 2026-12-12 — D1 (approved) decomposed → TASK-1084, TASK-1088, under EPIC-024.
- 2026-12-12 — D2 (approved) decomposed → TASK-1085, under EPIC-024.
- 2026-12-12 — D3 (approved) decomposed → TASK-1084, under EPIC-024.
- 2026-12-12 — D4 (approved) decomposed → TASK-1081, under EPIC-024.
- 2026-12-12 — D5 (approved) decomposed → TASK-1089, under EPIC-024.
- 2026-12-12 — D6 (approved) decomposed → TASK-1081, under EPIC-024.
- 2026-12-12 — D7 (approved) decomposed → TASK-1082, TASK-1088, under EPIC-024.
- 2026-12-12 — D8 (approved) decomposed → TASK-1086, TASK-1087, under EPIC-024.
- 2026-12-12 — D9 (approved) decomposed → TASK-1083, TASK-1087, under EPIC-024.
- 2026-12-12 — D10 (approved) decomposed → TASK-1084, under EPIC-024.
- 2026-12-12 — D11 (approved) decomposed → TASK-1082, TASK-1086, under EPIC-024.
- 2026-12-12 — D13 (approved) not decomposed yet: by the owner's decision, after D1–D11 have shipped.
- 2026-12-29 — D14 (approved, the owner at TASK-1088): the event bus passes events as stored, with typed readers; built in TASK-1088.
- 2026-12-29 — D13 (approved) decomposed → TASK-1163, TASK-1164, TASK-1165, TASK-1166, under EPIC-024 (after D1–D11 shipped, as the owner decided).
