---
id: FEATURE-001
created: 2026-05-28
---

# Birko.Web.Components — UI polish — Decisions

> The decision ledger for stakeholders. Every idea-branch is a row with exactly one **state**. Rows are never deleted — `removed` is a state, not a deletion — so the ledger stays auditable.

## Decisions

| ID | Decision | State | Rationale | Date | By | → Tasks |
|----|----------|-------|-----------|------|----|---------|
| D1 | bare attribute for inline form usage ([[STORY-001]]) | approved | Backfilled: decomposed into tracked work, so the scope decision was taken. Story is `in-progress`. | 2026-05-28 | ai | [[TASK-001]] |
| D2 | b-editable-table migration to bare components ([[STORY-002]]) | approved | Backfilled: decomposed into tracked work, so the scope decision was taken. Story is `in-progress`. | 2026-05-28 | ai | [[TASK-002]] |
| D3 | size attribute coverage ([[STORY-003]]) | approved | Backfilled: decomposed into tracked work, so the scope decision was taken. Story is `planned`. | 2026-05-28 | ai | [[TASK-003]] |
| D4 | Form-associated custom elements (ElementInternals) ([[STORY-023]]) | approved | Backfilled: decomposed into tracked work, so the scope decision was taken. Story is `in-progress`. | 2026-06-15 | ai | [[TASK-035]], [[TASK-132]], [[TASK-133]], [[TASK-136]], [[TASK-932]] |
| D5 | Display & disclosure components ([[STORY-028]]) | approved | Backfilled: decomposed into tracked work, so the scope decision was taken. Story is `done`. | 2026-06-19 | ai | [[TASK-039]], [[TASK-040]], [[TASK-041]] |
| D6 | Visible help text on form controls ([[STORY-050]]) | approved | Backfilled: decomposed into tracked work, so the scope decision was taken. Story is `in-progress`. | 2026-07-29 | ai | [[TASK-091]] |
| D7 | Work tracked directly on the epic, outside any story | approved | Backfilled: these tasks exist and are tracked, so the scope decision was taken. | 2026-05-28 | ai | [[TASK-053]], [[TASK-486]], [[TASK-488]], [[TASK-489]], [[TASK-490]], [[TASK-494]], [[TASK-495]], [[TASK-496]], [[TASK-579]], [[TASK-580]], [[TASK-582]], [[TASK-583]], [[TASK-584]], [[TASK-591]], [[TASK-592]], [[TASK-466]], [[TASK-467]], [[TASK-491]], [[TASK-492]], [[TASK-497]], [[TASK-543]], [[TASK-545]], [[TASK-548]], [[TASK-549]], [[TASK-550]], [[TASK-551]], [[TASK-552]], [[TASK-1121]], [[TASK-562]], [[TASK-563]], [[TASK-564]], [[TASK-568]], [[TASK-573]], [[TASK-597]], [[TASK-609]], [[TASK-745]], [[TASK-765]], [[TASK-777]], [[TASK-784]], [[TASK-786]], [[TASK-787]], [[TASK-788]], [[TASK-789]], [[TASK-790]], [[TASK-791]], [[TASK-797]], [[TASK-801]], [[TASK-802]], [[TASK-803]], [[TASK-804]], [[TASK-806]], [[TASK-807]], [[TASK-808]], [[TASK-809]], [[TASK-1122]], [[TASK-813]], [[TASK-814]], [[TASK-816]], [[TASK-817]], [[TASK-818]], [[TASK-819]], [[TASK-921]], [[TASK-922]], [[TASK-923]], [[TASK-924]], [[TASK-925]], [[TASK-926]], [[TASK-927]], [[TASK-928]], [[TASK-929]], [[TASK-930]], [[TASK-934]], [[TASK-935]], [[TASK-936]], [[TASK-937]], [[TASK-940]], [[TASK-943]], [[TASK-944]], [[TASK-945]], [[TASK-951]], [[TASK-952]], [[TASK-953]], [[TASK-954]], [[TASK-955]], [[TASK-961]], [[TASK-962]], [[TASK-963]], [[TASK-964]], [[TASK-965]], [[TASK-966]], [[TASK-967]], [[TASK-974]], [[TASK-975]], [[TASK-976]], [[TASK-978]], [[TASK-979]], [[TASK-980]], [[TASK-981]], [[TASK-982]], [[TASK-983]], [[TASK-985]], [[TASK-986]], [[TASK-989]], [[TASK-992]], [[TASK-1009]] |
| D8 | Whether `b-form.validate()` adopts the remaining native validity flags (`typeMismatch` first) beyond the shipped whitelist | changed | **Decided 2026-12-12 by the user, on [[TASK-134]]'s consumer sweep.** `typeMismatch` adopted on `type: 'email'` fields only, with the email rule's message (6 Symbio fields reach it, none had an email rule: 6 checks gained, 0 forms broken). `patternMismatch` / `tooLong` / `tooShort` stay excluded and their attributes unforwarded (a browser pattern matches the whole value and would break Symbio's image-URL prefix pattern; all 176 length fields have rules). On `type: 'number'` the declared `min`/`max`/`step` are forwarded and enforced (the user's follow-up decision, same day), and a field with no `step` gets `step="any"`, so the implicit step=1 that would have rejected fractions in ~110 Symbio fields never applies (12 fields declared a step that was dropped). `customError` and `valueMissing` unchanged. Each exclusion is pinned by a Playground check. Birko.Web v0.5.24. | 2026-12-12 | owner | [[TASK-134]] |
| D9 | Input adornments: `prefix` / `suffix` slots + `clearable` on text-like controls ([[STORY-057]]) | approved | Requested by the owner from a real consumer need: Presenter's landing Clear button shifts the row, and the owner chose "× inside the field" over a disabled or fade-in button beside it. `b-input` can't host one today (no slot, inner padding unreachable), and `b-search-input` already hand-rolls the same overlay with a per-size padding workaround. `b-input` first ([[TASK-484]]); other controls are a per-control verdict, not a blanket rollout ([[TASK-485]]). | 2026-09-24 | owner | [[TASK-484]], [[TASK-485]] |

**States:** `proposed` (fresh from grill, awaiting decision) · `approved` (build it) · `deferred` (not now — note unblock condition) · `changed` (approved but altered — record the delta) · `removed` (rejected / out of scope).

Only `approved` and `changed` rows generate tasks at `/feature decompose`. No row is terminal: a `deferred`/`removed` decision overturned by later evidence (incl. production feedback) is **reopened** by adding a *new* `proposed` row that links the superseded one — the old row is never deleted.

## History log

> Append-only. Every state change gets a dated line with the reason — this is the "why it changed", not just the current value.

- 2026-08-01 — **Ledger opened by backfill**, not by a `/feature new` interview. This feature was created to
  close the [[roadmap]] DV5 gap: `EPIC-001` had been tracked in `tasks/` since 2026-05-28 while this repo's
  `CLAUDE.md` committed to a family-wide `docs/features/` tree that did not exist.
- 2026-08-01 — What the rows above **do** claim: each names a real story or a real set of epic-direct tasks,
  and `→ Tasks` lists task IDs that exist. `Date` is the story's/epic's own `created`; `By` is the epic's
  recorded `owner`. State is `approved` because the work was decomposed and tracked — decomposition is
  the observable decision.
- 2026-08-01 — What they **do not** claim: no rationale text, alternative, or rejected option has been
  reconstructed. Where a real dated decision with reasoning exists it lives in `CHANGELOG.md` or
  `CLAUDE.md` § Recent Updates, which remain the authority for *why*. Rows carry no invented `deferred`
  or `removed` history, so the absence of such rows means "not recorded", not "never considered".
- 2026-08-01 — **D4** — [[TASK-136]] added by backfill: the `validate()` change itself
  (`Birko.Web.Components` `9402219`) had no task in this tree, because that line of work was driven from the
  consumer repos. Inside D4's approved scope — it is the seam between a form-associated control's validity
  and `b-form`'s schema layer — so no new decision row. Filed at `review`: the framework side is verified
  (226/226, every check falsified) but Symbio, which reported it, has not been re-checked end-to-end, and
  the nastiest half of that report is an **edit** that claims success while leaving the old value.
- 2026-08-01 — **D4** — [[TASK-132]] and [[TASK-133]] spawned while making `b-form.validate()` surface a
  control's own validity (`Birko.Web.Components` `9402219`). Both are pre-existing defects where `b-form`'s
  schema layer and a form-associated control disagree about the same field, so both fall inside D4's
  already-approved scope rather than being new: an unchecked `required` checkbox counts as filled, and a
  `radio` field is never resolved at all (its value never reaches `data`, and a `required` radio group can
  never be satisfied). Neither has a live consumer — swept all 16, zero use `required` on a toggle and zero
  use a `radio` schema field — which is why they survived and why closing them is safe now.
- 2026-08-01 — **D8 opened as `proposed`** by the same work. The whitelist that fix shipped is deliberately
  narrow, and widening it is a behaviour change a stakeholder would notice (a form starts rejecting input it
  accepted), so it does **not** ride along inside D4. [[TASK-134]] gathers the per-flag evidence; the row
  returns through `/feature decide` before any flag is adopted.
- 2026-09-24 — **D9 approved** by the owner while picking a design for Presenter TASK-006's Clear button. Filed as STORY-057; Presenter TASK-012 is blocked on [[TASK-484]].
- 2026-09-25 — D7 decomposed → [[TASK-488]] (`b-select` ignored `creatable`), with its follow-ups [[TASK-489]] (combobox ARIA + arrow keys) and [[TASK-490]] (a `creatable` multi-select in `b-form` is a no-op without page code).
- 2026-09-26 — D7 gains [[TASK-494]] (labelled b-* controls had no accessible name, found during TASK-488's screen-reader step) and its out-of-scope verdict [[TASK-495]] (file upload and date range drop the field label).
- 2026-09-26 — D7 gains [[TASK-496]] (picker inputs announce no popup; the b-select clear button is unnamed), found during the owner's screen-reader passes that closed [[TASK-489]] and [[TASK-495]].
- 2026-10-12 — D7: TASK-579, TASK-580 added (consumer asks filed from the storefront (b-rating, its TASK-012) and Presenter (b-modal title as a heading, its TASK-032)). No state change.
- 2026-10-13 — D7: TASK-582, TASK-583 added (Symbio asks, filed once Symbio decided them: the page tour button beside the title (its TASK-677), and a `base-list-page` live-refresh opt-in on the `entity-changed` contract (its TASK-898)). No state change.
- 2026-10-13 — D7: TASK-584 spawned from TASK-582 and done (a Playground smoke raced `b-input`'s ResizeObserver; FIELD-030). No state change.
- 2026-10-13 — D7: TASK-582 done, shipped in Birko.Web v0.1.3 and signed off on the published Playground. No state change.
- 2026-10-13 — D7: TASK-591 spawned from TASK-579 (the Playground alias map predates the per-component entry points). No state change.
- 2026-10-14 — D7: TASK-579 done, shipped in Birko.Web v0.1.4 and signed off on the published Playground. No state change.
- 2026-10-14 — D7: TASK-592 added (b-rating icon slot, asked for by the user after the TASK-579 sign-off; slot chosen over a built-in icon set and an app-wide setter). No state change.
- 2026-10-14 — D7: TASK-592 done (b-rating icon slot), signed off on the published Playground; ships in the next Birko.Web release. No state change.
- 2026-12-12 — **D8 decided (`changed`)** by the owner on [[TASK-134]]'s sweep: `typeMismatch` adopted for `type: 'email'` with the email rule's message; pattern / length flags stay excluded, guarded; number `min`/`max`/`step` forwarded and enforced, with `step="any"` when none is declared (the sweep found the dropped `step`; the owner first had them forwarded only, then asked for them enforced, step included). Shipped in Birko.Web v0.5.24.
