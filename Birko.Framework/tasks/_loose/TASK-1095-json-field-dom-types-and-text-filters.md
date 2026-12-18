---
id: TASK-1095
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-18
depends-on: []
blocks: []
related: [TASK-1094]
spawned-from: TASK-1094
pr: null
github-issue: null
jira-key: null
---

# A [JsonField] refuses the JSON DOM types, and a text filter on one reaches the database as LIKE

## Context

Found by the code-review pass at TASK-1093's merge gate, against TASK-1094 (committed 8d12b956, not pushed).

1. `JsonColumnField.IsScalarType` refuses any type whose System.Text.Json metadata kind is `None`. The JSON DOM types
   (`JsonElement`, `JsonNode`, `JsonObject`, `JsonArray`, `JsonDocument`) have custom converters and report `None` too, so
   `[JsonField] public JsonObject Payload` fails at mapping as "serializes to a scalar" — the most natural types for a JSON
   column. They can hold an object or array; the write-time check already refuses a scalar value.
2. The filter refusal (`DataBase.StoreColumnValues`, and the rule path) covers comparisons and IN lists only. A string
   method on a string `[JsonField]` (`x.Raw.Contains("a")`, `StartsWith`, `EndsWith`) is still translated to `LIKE`, which
   PostgreSQL refuses on `jsonb` ("operator does not exist: jsonb ~~ text") and the other providers answer by text.

## Acceptance criteria

- [x] The DOM types map as JSON columns; a scalar value held by one is refused at write, as for any type
- [x] A string-method filter on a `[JsonField]` is refused with `NotSupportedException`, on the lambda and rule paths
- [x] Tests on SQLite and live PostgreSQL; the schema-index-and-ddl spec updated

## Human test plan

N/A — fully covered by automated tests.

## Outcome

**DOM types:** `JsonColumnField.IsScalarType` lets System.Text.Json's DOM types through — `JsonNode` and its
subclasses `JsonObject` / `JsonArray`, `JsonElement`, `JsonDocument` — which report the same metadata kind (`None`) as a
scalar because they write through custom converters. `JsonValue`, which only ever holds a scalar, is still refused at
mapping. A DOM value holding a scalar is refused at write like any type, and an unset `JsonElement` (`ValueKind
Undefined`, which the serializer cannot write) is stored as null, as a null column reads back as one.

**Filters:** a filter reading a `[JsonField]` column as anything but a bare-column null check is refused with
`NotSupportedException` naming `[JsonField]`, in three places: any `string` method whose target or argument is a JSON
column (`Contains`, `StartsWith`, `EndsWith`, `ToLower`/`ToUpper`, `string.Equals`, `IsNullOrEmpty`); any comparison whose
operand reads one anywhere inside it (a fold, a coalesce, another column — an expression visitor over both sides); and a
rule's text operators (`Like`, `Contains`, `NotContains`, `StartsWith`, `EndsWith`), through `RuleColumnHoldsText`, the
gate both rule branches pass. Refusing there, not answering "matches nothing", was chosen because nothing would be a
plausible wrong answer.

Tests: SQLite 3 new facts (DOM round trip and `JsonValue` refusal, a DOM scalar refused at write, ten lambda filter forms
and three rule operators refused while null checks run); live PostgreSQL 2 (the DOM types are `jsonb` and round-trip; a
`Contains` filter is refused before the server's "jsonb ~~ text" error). Split (revert `DataBase.cs`,
`DataBase_RuleField.cs`, `JsonColumnField.cs`): 3 of 12 SQLite and 2 of 6 PostgreSQL facts fail — every new one; the rest
are TASK-1094's pins.

All 36 test projects importing the SQL code pass on live PostgreSQL, MySQL and SQL Server (19,195 tests).

Merge gate, correctness: pass 1, a column-to-column comparison through a fold escaped (fixed: the operand visitor);
pass 2, any null comparison was exempt, so `(x.Raw ?? x.Name) == null` escaped (fixed); pass 3, the exemption is now the
bare column of the row only (`ComparedField`), though its example (`x.Raw.Length == null`) was measured already refused by
TASK-860's untranslatable-member guard.

## Progress log

- 2026-12-18 picked (the user: "ok do 1095")
- 2026-12-18 implemented; SQLite and live PostgreSQL green; split measured; three review passes; spec schema-index-and-ddl and docs updated
