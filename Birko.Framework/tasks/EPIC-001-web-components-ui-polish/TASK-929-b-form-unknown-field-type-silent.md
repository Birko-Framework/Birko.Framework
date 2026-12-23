---
id: TASK-929
parent: EPIC-001
feature: FEATURE-001
status: done
priority: P3
assignee: null
created: 2026-11-15
depends-on: []
blocks: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# b-form renders an unknown field `type` as a text box, silently

Reported by the Symbio session (TASK-1090), 2026-11-15: a schema with `type: 'segmented'` (no such `FieldType`; the
right one was `option-group`) rendered a plain text input with no warning. Symbio's Playwright spec caught it, at the
cost of a gate-3 round. `_fieldTag`'s `default:` branch is `b-input` for text, password, email, number, and anything
else.

**Correction (2026-12-01):** TypeScript does not reject it. `FieldType` ends in `| (string & {})`, so that a schema
written as an object literal (where `type: 'text'` widens to `string`) compiles, and any string passes.

This is rulebook rule 41 ("a mapper that cannot express something refuses; it never drops it quietly") on a smaller
scale. Decide the answer before building:

- a `console.warn` naming the field and the type (cheap, keeps rendering), or
- refusing in `setSchema` (throw), which matches rule 41 but can break a consumer's form at runtime.

## Acceptance criteria

- [x] The behaviour for an unknown type decided (warn or refuse) and recorded here.
- [x] Known types listed in one place, which `_fieldTag` and the check share.
- [x] Playground check: an unknown type is reported, by name.

## Human test plan

N/A — fully covered by automated tests.

## Decision (the user, 2026-12-01)

**Show it in place, plus a registry.** A type that is neither built in nor registered renders an error box in that
field, naming the field and the type, and `console.error` reports it once per form. The rest of the form works. Asked
about consumers' own fields: they keep `type: 'custom'` (a named slot). For a type a consumer reuses across schemas,
`BForm.registerFieldType(type, render)` adds it. Refusing the whole schema was rejected, because one typo in a
JSON-configured form would take the form down; warn-only was rejected, because a typo still looks fine on screen.

Survey (2026-12-01): no consumer's b-form schema uses an unknown type. The two `segmented` / `async-select` hits in Symbio
are base-crud-page filter definitions, where both are valid filter types.

## Change (2026-12-01)

- Birko.Web `14b374f` (`task/TASK-929`, v0.5.12, merged into `release/v0.5.12`):
  - `BUILT_IN_FIELD_TYPES` is the one list, which the check reads; `_fieldTag` draws a registered type first.
  - `BForm.registerFieldType` refuses a built-in, `custom`, or a taken type. `BForm.isFieldType` answers whether b-form
    can draw a type.
  - An unknown type gets the `.b-form-field--unknown` error box; a missing `type` stays a text box.
  - A registered type's plain `change` (no `detail`) is read from `inputValue`; built-in types are unchanged.
- Playground `89075ce`: backport-smoke, 8 rows. On main the unknown-type rows fail: there it rendered a `b-input` and
  `getValues` held `status: ""`.
- Release tree: backport-smoke 537/537, verify clean, Core / Components / Shell tsc clean.
- Waits on the v0.5.12 tag (with TASK-601, 603, 670, 604).

**Release review (2026-12-01):** the code review of v0.5.12 found that Symbio's profile form uses `type: 'tel'` (missed by the
first survey, whose pattern needed `name` and `type` on one line). Under the first version the phone field became an error
box, and saving a profile would have erased the phone number. Fixed before the tag: the HTML input types (`tel`, `url`,
`color`, `month`, `week`, `datetime-local`) stay accepted as the text box they were; a field drawn as unknown is not
validated (`required` on it blocked every submit); the error box has no `role="alert"`. A full rescan of every
consumer's form-schema files found no other unknown field type. Rows red without the fixes. Birko.Web `31073ec`.

**Signed off by the user and merged, 2026-12-01:** Birko.Web v0.5.12 (`8ae5188`, tag v0.5.12, local), after the release code review.
