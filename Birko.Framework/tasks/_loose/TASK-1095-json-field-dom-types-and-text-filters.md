---
id: TASK-1095
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: todo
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

- [ ] The DOM types map as JSON columns; a scalar value held by one is refused at write, as for any type
- [ ] A string-method filter on a `[JsonField]` is refused with `NotSupportedException`, on the lambda and rule paths
- [ ] Tests on SQLite and live PostgreSQL; the schema-index-and-ddl spec updated

## Human test plan

N/A — fully covered by automated tests.
