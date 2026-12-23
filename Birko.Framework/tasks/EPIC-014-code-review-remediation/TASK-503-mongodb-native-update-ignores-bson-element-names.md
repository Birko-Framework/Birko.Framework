---
id: TASK-503
parent: EPIC-014
feature: FEATURE-014
status: done
priority: P2
assignee: ai
created: 2026-09-26
depends-on: []
blocks: []
related: [TASK-498]
findings: [FIELD-016]
pr: null
github-issue: null
jira-key: null
affects: [Birko.Data.MongoDB]
---

# MongoDB's native `PropertyUpdate` writes under the C# name, ignoring `[BsonElement]` / `_id` mapping

Found at TASK-498's close gate (correctness review); pre-existing, now reached by `$inc` as well as `$set`.

## Context

`Birko.Data.MongoDB/Stores/MongoPropertyUpdateTranslator.cs` (before TASK-498, the same code inline in both stores)
builds `Builders<T>.Update.Set(name, …)` / `.Inc(name, …)` from the **string** `PropertyInfo.Name`. A property renamed
with `[BsonElement("x")]`, a class map `MapMember(...).SetElementName(...)`, or `Id` mapped to `_id` is therefore
written under the C# name: the update creates a new field and leaves the mapped one untouched, with no error — a
write that reports success while persisting nothing the reader sees (rule 22).

The fix is the expression overloads (`Builders<T>.Update.Set(Expression<Func<T, TField>>, …)` / `.Inc(...)`), which
render through the serializer and honour the mapping, or resolving the element name from the class map.

## Acceptance criteria

- [x] A Set and an Increment on a `[BsonElement]`-renamed property update the mapped element (sync and async).
- [x] The string-representation refusal (TASK-498) keeps working on the mapped member.
- [x] Render test in `MongoPropertyUpdateTranslatorTests`; a live twin under the family's `BIRKO_MONGO_*` gate.

## Out of scope

- Elasticsearch's camelCase field naming, a separate mechanism.

## Implementation plan

1. Measure first: render and live tests on renamed members and the id, before any change.
2. If red, render the string-built `$set` / `$inc` through the class map's element name. If green, prove the tests can
   fail and record the finding as falsified (rule 54).

## Evidence 2026-11-28: falsified, guards kept

- **The defect does not reproduce on the driver in use (3.x).** `Builders<T>.Update.Set(string, …)` / `.Inc(string, …)`
  build a string field definition, and the driver renders it through the document serializer, which maps a member name
  to its element. Measured before any change: `$set` of a `[BsonElement("n")]` member renders as `n`, `$inc` of
  `[BsonElement("c")]` as `c`, a set of `Guid` as the id's element; live, a Set and an Increment land on `lbl` / `cnt`
  and no field under the C# name appears.
- **The tests can fail:** with the `$set` built as a raw document under the C# name (the defect as described), both
  render tests and the live test fail; restored, they pass. The pipeline path (TASK-826) builds a raw document, which
  the driver does not map, so it keeps its own `ElementName` lookup; the translator says so now.
- **Kept as guards:** `MongoPropertyUpdateTranslatorTests` (renamed set and increment, the id, the refusal on a renamed
  string-stored member) and `PropertyUpdateIncrementLiveTests.TASK_503_…` (live). The sync store renders through the
  same translator. MongoDB suite 545/545 live.
