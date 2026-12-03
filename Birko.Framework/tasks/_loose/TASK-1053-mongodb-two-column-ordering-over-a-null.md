---
id: TASK-1053
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-03
depends-on: []
blocks: []
related: [TASK-1025, TASK-867]
findings: []
pr: null
github-issue: null
jira-key: null
---

# MongoDB and Cosmos DB: an ordering of two columns matches a row where one of them is null

## Context

Found by [[TASK-1025]]'s char filter contract on 2026-12-03. On MongoDB, `x => x.Letter > x.Opt` (a `char` and a
`char?`) returned the row whose `Opt` is null. C# answers false for any lifted comparison with null, so it matches only
non-null rows. MongoDB ranks null below every value, so `value > null` is true there.

TASK-867 fixed this for a comparison with a null **constant** (`x.Score > null`, `NullOrderingFold`); a comparison of two
**columns**, either of which may hold null, is not covered. Measured only for the char pair; the same shape over two
`int?` columns (or any nullable pair) is expected to behave the same, but is not measured yet. Measure that first.

A wrong answer with no error. A filtered update or delete with such a filter would touch the null rows too.

## Acceptance criteria

- [x] Measured over at least two nullable types (char and int), red first.
- [x] `<`, `<=`, `>`, `>=` of two columns match no row where either is null, as C#; a store contract covers it.
- [x] Checked on the other backends with native ordering (Cosmos DB, Elasticsearch scripts) in the same test.

## Human test plan

N/A — fully covered by automated tests.

## Outcome (2026-12-03)

- **Measured on all eleven backends** (int? pairs, an int against an int?, a char? pair; `>`, `>=`, `<`, `<=`, a
  negation, an OR): **MongoDB** got every shape wrong (null ranked below every value: `A > B` matched `B` null, `A < B`
  matched `A` null, `!(A > B)` missed the null rows); **Cosmos DB** got `>=` and `<=` wrong (two nulls matched); SQL,
  InMemory, JSON and XML were right; Elasticsearch and RavenDB refuse any two-field comparison, as before. So the scope
  is wider than the title: Cosmos DB too.
- **Fix, one producer:** `NullOrderingFold` (TASK-867's rewrite, which MongoDB, its views, Cosmos DB, Elasticsearch and
  RavenDB already run) now also guards a lifted ordering whose both operands read the row: each operand that can be null
  gets `!= null` (`x.A != null && x.B != null && x.A > x.B`), which is what C# means by it. An operand widened from a
  non-nullable type is not guarded; an ordering against a value is left alone (every backend answers it already).
- **Tests:** `NullPairOrderingContract` (`tests/Shared/StoreContract`), 11 cases on all eleven backends (Elasticsearch
  and RavenDB declared as refusing two fields), red first with the fix stashed (MongoDB 12 failing, Cosmos DB 2), green on
  all eleven after. `Task1053NullPairOrderingTests` (offline, 12): each guarded filter compiled against the original;
  orderings against a value and of non-nullables left alone; TASK-867's fold unchanged. TASK-1025's char contract gets
  back its full `Letter > Opt` case (narrowed to non-null rows while this was open). TASK-867's
  `NullOrderingFoldTests` no longer lists `Score > Score` as untouched: it is now guarded, on purpose.

- Signed off by the user on 2026-12-03.
