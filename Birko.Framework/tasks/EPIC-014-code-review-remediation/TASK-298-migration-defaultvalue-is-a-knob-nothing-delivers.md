---
id: TASK-298
parent: EPIC-014
feature: FEATURE-014
status: done
picked-by: fix-next
priority: P2
assignee: ai
created: 2026-09-07
depends-on: []
blocks: []
related: [TASK-264, TASK-296]
findings: []
pr: null
github-issue: null
jira-key: null
---

# A migration can declare a column default, and no connector emits one

## Context — measured at TASK-264's Step 0

`ICollectionBuilder.WithField(..., object? defaultValue = null)` accepts a default, and
`FieldDescriptor.DefaultValue` carries it. Measured 2026-09-07: **no connector emits a `DEFAULT` clause
anywhere** — grepping `DEFAULT` across `Birko.Data.SQL/SQL/Connectors/` returns nothing, and
`FieldDefinition` composes only the type, `UNIQUE`, `NOT NULL` and `PRIMARY KEY`.

So the value is accepted and silently discarded. TASK-264 fixed the four descriptor properties whose
consequence was a *wrong* column (`MaxLength`, `Precision`/`Scale`, `ColumnName`, `IsIgnored`) and
deliberately left this one, because it is not a dropped assignment — the DDL support does not exist.

## Why it matters

§ Conventions' rule from TASK-296: **a knob may only offer what the mechanism can actually deliver.**
That entry is about `SqLiteSettings.JournalMode` refusing the four non-persistent journal modes rather
than accepting them and doing nothing; this is the same shape in the migrations API. A migration author
writing `defaultValue: 0` on a new `NOT NULL` column reasonably expects existing rows to be backfilled,
and on every provider they get either a failed `ALTER` or a column of nulls.

Note the asymmetry with `[DefaultValue]` on the attribute path — worth checking whether that is honoured
before deciding, because if it is, the two doors give different answers about the same declaration
(§ TASK-274).

## What to decide

1. **Emit the DDL.** `DEFAULT <literal>` is per-provider but not hard, and the escaping producer already
   exists — `Birko.Data.SQL.SqlLiteral.EscapeLiteral` (TASK-253), which is exactly the sink type it was
   built for: a constant in a statement that takes no parameters. Needs a decision on typed literals
   (booleans, dates, `CURRENT_TIMESTAMP`-style expressions vs values) — an expression default is the
   uncontainable-parameter shape TASK-260 dealt with, so it must not be a raw passthrough.
2. **Refuse it.** Throw when `DefaultValue` is set, naming the limitation. Affordable — TASK-247/259
   measured 0 production consumers of `ISchemaBuilder` — and honest, but it removes an API surface
   somebody may be about to use.
3. **Document it as inert.** Cheapest, and the weakest: this is the state that already exists, minus the
   silence.

Option 1 if the attribute path honours defaults (the two doors must agree); otherwise 2.

## Acceptance criteria

Rescoped 2026-12-07, before the code, by the user's decision (option 3 below the original three: remove the option).

- [x] Established whether the attribute path honours a default: it does not (no `[DefaultValue]` reader anywhere in
      Birko.Data.*), so the two doors now agree on "no declared default".
- [x] `DefaultValue` is no longer accepted and discarded: `ICollectionBuilder.WithField`'s `defaultValue` parameter and
      `FieldDescriptor.DefaultValue` are removed from the interface, `SchemaBuildLedger` and all six builders (SQL,
      CosmosDB, Elasticsearch, InfluxDB, MongoDB, RavenDB), so a migration that sets one does not compile.
- [x] ~~If emitting: `SqlLiteral.EscapeLiteral`, expression defaults refused~~: not emitting, so not applicable.
- [x] Proven able to fail: `Task298NoColumnDefaultTests` (2 tests) fail with the option restored.

## Out of scope

- `MaxLength` / `Precision` / `Scale` / `ColumnName` / `IsIgnored` — TASK-264 owns those and is done.
- Backfilling existing rows on `ALTER TABLE ADD` with a default. That is a data migration decision, not
  a DDL one, and it needs its own answer.

## Human test plan

- [ ] N/A — mechanical; the proof is the emitted DDL and a live column default per provider.

## Implementation plan

_Populated by `/tasks plan TASK-298` — leave empty until then._

## Decision (the user's, 2026-12-07)

Asked with the three options above. The user asked what separates "refuse at runtime" from "delete the option" when
nothing uses it: nothing today, only when a caller finds out (when the migration runs, or when it compiles). With every
consumer in reach and none passing a default, deleting is the simpler and clearer of the two. Decided: **delete it**.

## Outcome

A migration could write `WithField(..., defaultValue: x)`, and every schema builder accepted the value and silently
threw it away, so the column got no default and nobody was told. The option is now gone: the parameter is removed from
`ICollectionBuilder.WithField` (and `SchemaBuildLedger` and all six builders), and the `DefaultValue` property from
`FieldDescriptor`, so code that sets one no longer compiles.

- **Proof (step 6):** with the old code restored (the nine production files and the old test fake), 2 of 37 in
  Birko.Data.Migrations.Tests fail: fix-dependent = `Task298NoColumnDefaultTests.WithField_takes_no_default_value`,
  `Task298NoColumnDefaultTests.A_field_descriptor_carries_no_default_value`. The other 35 pass either way: contract
  pins, not evidence.
- **Judgement calls:** emitting a SQL `DEFAULT` was rejected because the model path declares no default, so the two
  doors would disagree (the task's own rule). A runtime refusal was rejected for deletion: no caller exists, and a
  compile error is the earlier, clearer signal. TASK-510's `DEFAULT` for a NOT NULL column added to a populated table
  (`default(T)`, the back-fill) is a different value and is untouched.
- **Checked:** the whole solution builds; Birko.Data.Migrations.* and Birko.Data.Patterns.Tests, 9 suites, 750/750.
  No consumer passes the parameter (DraCode's one `defaultValue:` is another API).
- **Spec:** `schema-index-and-ddl` no longer lists `DefaultValue` on `FieldDescriptor` (one requirement, one scenario);
  scoped edit, evidence pass not re-run.
- **Flagged, not fixed:** none.

## Progress log

- step 2 — picked; ranked above TASK-327 because a declared column default is silently discarded (key 3, silence: a
  migration author gets a column of nulls or a failed ALTER, no error), where TASK-327's three verified lows change no
  behaviour; the 21 triage tasks are finding bundles, and TASK-146/233/330/478 (decisions) and TASK-148 (blocked) are
  excluded
- step 3 — verified: held. 2026-12-07: `FieldDescriptor.DefaultValue` is assigned (SqlSchemaBuilder) and read nowhere;
  all six `ICollectionBuilder`s (SQL, CosmosDB, Elasticsearch, InfluxDB, MongoDB, RavenDB) accept `defaultValue` and
  drop it. TASK-510's `AddColumnDefinition` `DEFAULT` is a different value, `default(T)` for a NOT NULL column added to
  a populated table, not a declared one. Attribute path: no `[DefaultValue]` reader anywhere in Birko.Data.*, so the
  model path honours no declared default. No caller passes `defaultValue:` to a schema builder (Consumers grep:
  DraCode's one hit is `GetMaxParallel`, another API).
- step 3b — not planned: the change is one mechanical removal across nine files, criteria rescoped by the decision,
  no unknowns left after step 3; decision asked and answered in the session
- step 4 — layer: local
- step 5 — fix in ICollectionBuilder, SchemaBuildLedger, FieldDescriptor and the six schema builders; tests in
  Task298NoColumnDefaultTests; solution builds; 9 suites 750/750 green
- step 6 — reverted fix: 2/37 failed; fix-dependent = the two Task298NoColumnDefaultTests; contract pins = the other 35
- step 7 — respecced schema-index-and-ddl; requirements changed: Portable field descriptor (and its default-constructed
  scenario)
- step 8 — closed inline (single-branch): diff reviewed against the rulebook, one commit; outcome in status:, commit in
  git log
