---
id: TASK-915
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

# Rules: support a `Like` pattern with an interior `%`

## Context

Filed at the user's request (2026-11-11). TASK-882 refuses a rule `Like` with an interior `%` (`a%b`) by name on every
runner, because the compiled rule has no form a store can translate, so the runners cannot give one answer (before:
memory matched nothing, SQL compared the literal text). Supporting it means: the pattern in `RuleEvaluator` and the
compiled rule (`OrdinalIgnoreCase`, as the other string operators), and a translation every store accepts (SQL `LIKE`
with escaping through TASK-869's exact form; MongoDB regex; ES wildcard; Cosmos `RegexMatch`/`LIKE`; others refuse).

**Decided by the user (2026-12-28):** build it now: an interior `%` in a rule `Like` is supported on every runner (OrdinalIgnoreCase, as the other string operators); a store with no form refuses by name.

## Acceptance criteria

- [x] Measure the candidate translations per store against the in-memory answer (rule 54).
- [x] Implement on every runner or keep refusing where a store cannot match; tests red before.

## Out of scope

- The other rule leftovers (TASK-916).

## Progress (2026-12-28): phase 1 done, phase 2 open

**Phase 1 (committed):** an interior `%` is supported in memory, in the compiled rule and on every SQL provider.
- `RuleLikePattern`: ordered literal runs (consecutive `%` one run), one matcher (`IsMatch(value, comparison)`: runs in
  order, no overlap, anchored unless the pattern starts / ends with `%`), `Matches(value, pattern)` as the compiled form of
  a multi-run pattern. `RuleEvaluator`'s TASK-1131 pre-pass and the TASK-1132 early parse existed only to refuse; removed
  (rule 53).
- SQL: `ConditionType.Pattern` (OrdinalIgnoreCase) from the rule converter and from the parser
  (`RuleLikePattern.Matches(column, constant)`), rendered through `SqlStringMatch`'s pattern forms: C#'s case classes
  joined by `%` (SQL Server's bracket `LIKE`) or by the engine's any-run (PostgreSQL `.*`, ICU `[\s\S]*`); SQLite through
  `birko_string_match` kind 4.
- **Measured live:** the shared rule contract's interior-`%` shapes (`a%b`, `%a%b%`, `a%b%`, `%a%b`, `ab%ba` against `aba`,
  `a%%b`, `A%_%C`, `%I%` against `ı`, a value holding a newline), checked against an independent regex oracle over
  upper-invariant text: 864/864 on SQLite, SQL Server, MySQL and PostgreSQL, as a SQL rule and as a compiled rule through
  the store; Rules 1441. The refusal pins (TASK-882, TASK-1131, TASK-1132, SH-M362, `OneRuleTranslatorTests`,
  `RuleSpecificationMatchAllTests`, `Task882RuleConditionTests`) inverted per rule 56.

**Phase 2 (open):** MongoDB, Elasticsearch, RavenDB and Cosmos DB refuse the compiled pattern by name today (measured:
`ExpressionNotSupportedException`, `NotSupportedException`, `NotSupportedException`, Cosmos `DocumentQueryException` naming
`Matches`); declared as inverted gaps in `RuleStringOrderingContract`. Candidates to measure: MongoDB `$regex` over C#'s case
classes (as SQL does), Cosmos `RegexMatch`, Elasticsearch `regexp` on the keyword field; RavenDB has no exact form found yet.

**Found on the way, filed as TASK-1159 (P1):** Elasticsearch and RavenDB answer `StartsWith` / `Contains` with
`OrdinalIgnoreCase` case-sensitively (a simple rule `Like "b%"` read `b` but not `B`), a silent wrong answer older than this task.

## Outcome (2026-12-28): phase 2 done, task complete

**Phase 2:** the document stores answer an interior `%` exactly, or refuse by name.
- `Birko.Data.Text.LikePatternRegex` (Birko.Data.Core, matched by name so Core does not reference Birko.Rules) builds the regex
  from `OrdinalCaseClasses` (the case-class producer TASK-1159 moved down from SQL): case classes per literal character,
  other characters escaped, any run for `%`, anchored unless the pattern starts / ends with `%`.
- **MongoDB:** `RuleLikePattern.Matches` → `x != null && Regex.IsMatch(x, regex)` (`$regex`), in `MongoStringComparison.Checked`
  at every filter funnel (stores, aggregates, views); PCRE `\A` / `\z`, `[\s\S]*`.
- **Cosmos DB:** → the SDK's `RegexMatch(object, string)` in `CosmosFilterRewrite.Prepare`. Measured: its LINQ refuses
  `Regex.IsMatch` (`DocumentQueryException`), so the shared rewrite takes a per-store match call.
- **Elasticsearch:** → a `regexp` query on the keyword field (`.*`; Lucene anchors the whole term).
- **RavenDB:** refuses by name (declared; no exact case-insensitive form).

**Measured live:** `RuleStringOrderingContract.A_compiled_interior_like_rule_reads_what_CSharp_selects` with `b%a`, `%a%n%`,
`A%E`, `b%%`, `%b% `, `a%b` against a value holding a newline, `%I%` against `ı`, `%a%a%a%`: MongoDB, Elasticsearch and Cosmos DB
answer as C# (their refusal declarations removed, so the test now asserts equality); RavenDB refuses as declared.

The Cosmos emulator had to be recreated (the user's approval): it answered every call "ResourceType PartitionKeyRange is
unexpected" even after restarts.

Suites live: Cosmos DB 728 (+ views 178), MongoDB 665 (+ views 51), Elasticsearch 858 (+ views 49), RavenDB 592, Rules 1441,
InMemory 564, SqLite 3636, MongoDB consumers, and every StoreFactory-based suite's Cosmos cases (Workflow 16, OAuth 34,
StoreFactory 2, Sync 7, Outbox 18, Grants 7). Specs specifications-and-paging and backend-store-implementations respecced.

## Human test plan

N/A — fully covered by automated tests.

## Implementation plan
