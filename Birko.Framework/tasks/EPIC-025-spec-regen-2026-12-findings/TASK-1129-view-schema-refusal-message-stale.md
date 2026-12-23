---
id: TASK-1129
parent: EPIC-025
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
priority: P3
assignee: ai
created: 2026-12-23
depends-on: []
blocks: []
findings: [SH-R1223-07]
pr: null
github-issue: null
jira-key: null
---

# The view generator's refusal for a schema-scoped table still says it has no connector

## Context

Read from code: the refusal for a view over a table declared in a schema says "this generator has no connector to render it", but `CreateView` now always passes the migration's connector (TASK-891 and after). The refusal still works; its message misleads.

Spec area: `migrations`. Filed from the 2026-12-23 spec regen ([[EPIC-025]]).

## Acceptance criteria

- [x] The message says why it is refused as things are now
- [x] A test pins the message

## Outcome (2026-12-23)

**Real, message only.** The refusal of a view over a schema-declared table said "this generator has no connector to
render it", but a migration's `CreateView` always passes its connector (TASK-891, TASK-907). The refusal itself still
holds: with or without a connector the generator writes each table under its bare name, quoted with its own `quoteChar`,
and never renders the schema the way the connector stores it (a qualifier on PostgreSQL / SQL Server, a `schema__`
prefix on MySQL / SQLite), so the view would read the default schema's table.

**Fix:** the message now says exactly that, and still points at the connector's `CreateView`; the comment above it too.
Rendering schemas through the connector (its `ViewRelation`) would lift the refusal, a behaviour change outside this task.

**Pinned:** `Task272SchemaViewGeneratorTests.With_a_connector_the_refusal_says_the_schema_is_not_rendered_not_that_there_is_no_connector`
(the whole message, with a SQLite connector), failing on the old message. View.Migrations 50/50. Spec `migrations`
respecced.

## Human test plan

N/A — fully covered by automated tests, unless reproducing shows otherwise.
