---
id: TASK-916
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
# blocked: <reason> — set by /tasks block, never by hand; status stays as it is; /tasks unblock removes it
priority: P3
# assignee — one of: agent (default), unassigned, human, or an installed agent type's name; ai is read as agent, never written
assignee: agent
created: 2026-11-11
depends-on: [TASK-882]
blocks: []
findings: []
pr: null
github-issue: null
jira-key: null
---

# Rules: remaining two-answer shapes after TASK-882

## Context

Found by TASK-882 (2026-11-11), not fixed there:
- On a NULL member, `RuleEvaluator` has no declared type, so it cannot tell a rule value is unconvertible:
  `OptState NotEqual "Bogus"` is true there, while the compiled rule matches nothing.
- The evaluator orders strings culturally, the compiled rule matches nothing (SH-M291).
- `Name Equal 5` against `"05"`: the evaluator compares numerically, the compiled rule compares the text `"5"`.
- Guid ordering on SQL Server (`uniqueidentifier` byte order) vs C# not measured.

**Decisions (the user, 2026-12-27):**
- A text ordering in a rule (`GreaterThan` / `GreaterThanOrEqual` / `LessThan` / `LessThanOrEqual` / `Between` on a string)
  is **Ordinal in every engine**, following TASK-909 / TASK-907 / TASK-895 (asked "did we not do some ordinal default in a
  similar case?"; yes, those three); SQL renders an exact per-provider comparison and refuses by name where it has none.
- An unconvertible rule value on a null member **matches nothing in memory too**, as in the compiled rule: the evaluator
  reads the property's declared type even when the value is null.

## Acceptance criteria

- [x] Measure each against the C# lambda (rule 54).
- [x] One answer per rule wherever it runs, or refused by name; tests red before.

## Out of scope

- Interior `%` (TASK-915).

## Outcome (2026-12-27), item by item

1. **Unconvertible value on a null member:** fixed (the user's decision: match nothing). Measured before:
   `OptState NotEqual "Bogus"` matched the null rows in `RuleEvaluator` and nothing compiled. `IRuleContext.FieldType`
   (default null; `ObjectRuleContext` reports the property type) lets the evaluator convert the value to the declared
   type; one that does not convert matches nothing, negated or not. A dictionary context declares no types and keeps
   the old answer (recorded; excluded from the dictionary case of the contract with the reason).
2. **String ordering:** fixed (the user's decision: Ordinal everywhere, following TASK-909/907/895). Measured before:
   `Name GreaterThan "B"` took only `Banana` in memory (culture), nothing compiled (SH-M291 degrade), and the column's
   collation in SQL. Now:
   - in memory: `ComparisonHelper` orders two strings by `string.CompareOrdinal`;
   - compiled: `x.Name != null && string.CompareOrdinal(x.Name, v) <op> 0`;
   - SQL rules: string orderings and `Between` bounds are marked Ordinal and rendered by
     `SqlValueFragmentDialect.OrdinalOrdering` (both sides through TASK-909's Ordinal key), refused where none;
   - SQL parser: translates `string.CompareOrdinal(column, value) <op> 0`, so a rule passed as a `RuleSpecification`
     answers the same; NULL column as C# (`< 0` takes it); other `CompareOrdinal` shapes stay refused by name;
   - other stores, measured live (`RuleStringOrderingContract`): Cosmos DB answers as C#; MongoDB, Elasticsearch and
     RavenDB refuse by name (declared, inverted tests). All four had matched nothing silently before.
3. **`Name Equal 5` against `"05"`:** measured, already one answer (both `5` only). Pinned.
4. **Guid ordering on SQL Server:** measured and fixed. With values that split the two orders,
   `Ref LessThan ffffffff-0000-…` and `Ref GreaterThan 00000000-…-ffffffffffff` read other rows than C# on SQL Server
   (uniqueidentifier orders by its last group first); PostgreSQL, MySQL, SQLite matched. `ComparisonConditionStrategy`
   renders a Guid ordering through `GuidOrdering`, on SQL Server both sides as `CONVERT(CHAR(36), …) COLLATE
   Latin1_General_100_BIN2`. This also covers a caller's lambda `x.Ref > g`.

**Proof the guards can fail:** the Rules measurement test failed on the old code (memory `[Banana]` vs compiled `[]`;
`[05,Banana]` vs `[]`); the Guid shapes failed 5 forms on SQL Server before the fix; the `CompareOrdinal` shapes were
refused by name before the parser change (21 contract failures on SQLite).

**Inverted pins (rule 56):** `OneRuleTranslatorTests.Ordering_strings_is_ordinal` (was "matches nothing"),
`SpecificationPagingTriageTests.A_string_ordering_is_ordinal_in_the_store_and_in_memory`; the composite dispatch test
now observes dispatch through a stub evaluator; `CompareOrdinal(Text, "b") < 0` moved from refused to answered in
`StringEqualityContract`; CallCast's refused shape is now `CompareOrdinal(Code, Name)` (two columns).

Suites: Rules 1406, Patterns 168, Data.SQL 1294, SqLite 3568, SQL.Views 4058, live SQL Server 3002, MySQL 2964,
PostgreSQL 2947, MongoDB 630, Elasticsearch 825 (one reindex test failed once and passed alone), RavenDB 559,
Cosmos DB 695, EventBus 147, Validation 140, InMemory 539. Specs respecced: validation-and-rules,
specifications-and-paging, filter-expression-translation.

## Human test plan

N/A — fully covered by automated tests.

## Implementation plan
