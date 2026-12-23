---
id: TASK-1121
parent: EPIC-001
feature: FEATURE-001
status: done
priority: P1
assignee: ai
created: 2026-10-11
depends-on: []
blocks: []
findings: [FIELD-024]
pr: null
github-issue: null
jira-key: null
---

# A validator's refusal never reaches the screen — problem+json was read as text, and its entries printed as [object Object]

> **Renumbered from TASK-554 on 2026-12-23:** that id was also given to another task (the one that keeps it). Commits and notes before this date call this task TASK-554.

## Context

Found 2026-10-11 in the human click-through of Symbio TASK-903 (tenant settings, order-tracking URL). Save was refused
(400, nothing stored) and **nothing appeared on screen**: no field error, no toast. Two Birko.Web defects, each enough
on its own, and both on every form that reads a validator's refusal, not only that page:

1. **`ApiClient` parsed only `application/json`.** ASP.NET sends a validation refusal as `application/problem+json`, so
   `resp.data` was the raw JSON **string**. `showFormError` found no `errors` map, and `apiErrorMessage` returned the
   whole string as "the message". Measured: the b-form error map held the full problem JSON on the fallback field.
2. **`showFormError` stringified each entry.** Symbio's validator sends `{ errorCode, message }` objects, so a parsed
   body would have printed `[object Object]` under the field.

Also: `apiErrorMessage` returned the generic ProblemDetails `title` ("Validation failed") ahead of the field's own
sentence, although the Core README already promised "the first validation message".

Symbio's `form-level-error.spec.ts` did not catch either one. Its refusal is a service `Result` (`{ error: { message } }`
as plain `application/json`); this is the validator half.

## Acceptance criteria

- [x] `ApiClient` parses any JSON media type (`/[/+]json\b/i`: `application/json`, `application/problem+json`,
      `…+json`).
- [x] `fieldErrorText(entry)` (core/http, exported) reads a string entry or `{ message }`. `showFormError` uses it.
- [x] `apiErrorMessage`: `detail`, then the first field message, then `title`, then a string.
- [x] READMEs of Core (`apiErrorMessage`) and Components (`showFormError`) say so.
- [x] Guard in the consumer: Symbio `tests/ui-e2e/tenant-settings-tracking-url.spec.ts`. It asserts the Slovak sentence
      is on the field and visible, is not the raw JSON and not `[object Object]`, and that nothing is stored.
      Mutation-checked: reverting either fix alone turns it red. `form-level-error.spec.ts` stays green.
- [x] Symbio's gate 3 green with the change (every page's error handling goes through it): 475 tests, 0 failed, 0 flaky (2026-10-11).
- [x] Tag on the next push (README § Versions: a fix → PATCH). — `v0.1.1` on Birko.Web `bb89c49`, pushed to origin.

## Out of scope

- Unit tests inside Birko.Web. The repo has none for `core/http`; the consumer specs are the guard today.

## Human test plan

- [x] In Symbio, tenant settings → save an invalid order-tracking URL. Expected: the Slovak validation sentence shows
      under the field, no raw JSON, no `[object Object]`, nothing stored.
  - **Passed 2026-10-12:** signed off by the user.
