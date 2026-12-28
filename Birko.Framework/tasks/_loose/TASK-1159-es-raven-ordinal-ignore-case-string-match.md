---
id: TASK-1159
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
# blocked: <reason> — set by /tasks block, never by hand; status stays as it is; /tasks unblock removes it
priority: P1
# assignee — one of: agent (default), unassigned, human, or an installed agent type's name; ai is read as agent, never written
assignee: agent
created: 2026-12-28
depends-on: []
blocks: []
findings: [FIELD-1159]
pr: null
github-issue: null
---

# Elasticsearch and RavenDB answer an OrdinalIgnoreCase string match case-sensitively

## Context

Found by TASK-915's measurement (2026-12-28, live): a filter `x.Code.StartsWith("b", StringComparison.OrdinalIgnoreCase)`
(what a rule `Like "b%"`, `StartsWith` or `Contains` compiles to) read only `b` on **Elasticsearch** and **RavenDB**, where
C# also matches `B`, `Banana` and `B ` (`RuleStringOrderingContract`, pattern `b%%`: expected rows 1, 2, 5, 7; got 5). A
silent wrong answer: the comparison argument is dropped and the match is case-sensitive. MongoDB refuses
`OrdinalIgnoreCase` by name (the driver), Cosmos DB answers it as C#, every SQL provider answers it exactly (TASK-869).

Declared in the contract as `KnownCaseInsensitiveGap` (inverted, rule 56) on both stores.

## Acceptance criteria

- [x] Measure `Contains` / `StartsWith` / `EndsWith` / `Equals` with `Ordinal` and `OrdinalIgnoreCase` on both stores (rule 54).
- [x] Each answers as C# (`OrdinalIgnoreCase`'s own case classes, as TASK-869 does for SQL) or is refused by name; the
      inverted gap declarations are removed; tests red before.

## Outcome (2026-12-28)

**Measured first (rule 54),** a new shared case (`StringExactContract.Contract_a_string_method_with_a_comparison_reads_what_CSharp_selects`:
`StartsWith` / `Contains` / `EndsWith` / static `string.Equals` with `Ordinal` and `OrdinalIgnoreCase`, ASCII and `café` /
`CAFÉ`) on eleven stores:
- **Elasticsearch: wrong** for `OrdinalIgnoreCase` (the comparison was ignored; the prefix / wildcard query is exact).
- **RavenDB: wrong** for `OrdinalIgnoreCase` (its exact queries, TASK-1054, dropped the comparison); `Contains` refused.
- **MongoDB: wrong** for `string.Equals(…, OrdinalIgnoreCase)` on non-ASCII (the driver lower-cases ASCII only: `café` missed
  `CAFÉ`); the other methods with a comparison refused by the driver. A third instance, found by adding the non-ASCII case.
- Cosmos DB right, except the static `string.Equals` (its LINQ refuses it); SQL providers, InMemory, JSON, XML right.

**Fixed:**
- Elasticsearch: `OrdinalIgnoreCase` → a `regexp` on the keyword field over C#'s case classes, exact by construction (the
  producer moved to `Birko.Data.Text.OrdinalCaseClasses` in Birko.Data.Core; `SqlStringMatch.Elements` delegates); static
  `string.Equals` now translated; any other comparison refused by name.
- RavenDB: any comparison but `Ordinal` refused by name (`RavenFilterRewriter`); no exact case-insensitive form exists.
- MongoDB: `string.Equals` with any comparison but `Ordinal` refused by name before the driver (`MongoStringComparison`,
  wrapped around every `NullOrderingFold.Rewrite` funnel: both stores, aggregates, views).

**Proof:** the cases failed exactly as listed on the old code (the measurement); now 11/11 stores pass, with MongoDB, RavenDB
and Cosmos DB declaring their refusals (inverted). TASK-915's `KnownCaseInsensitiveGap` on Elasticsearch flipped and was
removed; RavenDB's became a declared refusal.

**Behaviour change for consumers:** on RavenDB a rule `Like` / `StartsWith` / `Contains` (they compile to `OrdinalIgnoreCase`)
and any `OrdinalIgnoreCase` string method now throw `NotSupportedException` instead of answering case-sensitively; on MongoDB
`string.Equals(…, OrdinalIgnoreCase)` throws.

Suites live: InMemory 564, JSON 566, XML 644, Data.SQL 1294, SqLite 3636, SQL Server 3063, MySQL 3025, PostgreSQL 3011,
MongoDB 662 (+ views 51), Elasticsearch 855 (+ views 49), RavenDB 589 (+ views 23), Cosmos DB 715, Rules 1441, and the
RavenDB / MongoDB consumers (BackgroundJobs, EventSourcing, Localization, Migrations). **Not verified:** the Cosmos DB cases
of the StoreFactory-based suites (Workflow, OAuth, Outbox, Grants, Sync, StoreFactory) failed with the emulator's
"ResourceType PartitionKeyRange is unexpected", after the direct Cosmos suite had passed; after a restart even the direct
suite failed, so the emulator was broken. No Cosmos DB code changed here. Spec backend-store-implementations respecced.

## Human test plan

N/A — fully covered by automated tests.

## Verification note (2026-12-28)

The Cosmos DB cases left unverified above were run after the emulator was recreated (with TASK-915 phase 2): Workflow 16,
OAuth 34, StoreFactory 2, Sync 7, Outbox 18, Grants 7, all passing; the direct Cosmos DB suite 728.
