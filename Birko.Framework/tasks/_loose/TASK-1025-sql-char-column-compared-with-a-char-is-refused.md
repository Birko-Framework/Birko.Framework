---
id: TASK-1025
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: done
# blocked: <reason> — set by /tasks block, never by hand; status stays as it is; /tasks unblock removes it
priority: P2
# assignee — one of: agent (default), unassigned, human, or an installed agent type's name; ai is read as agent, never written
assignee: agent
created: 2026-11-28
depends-on: []
blocks: []
related: [TASK-150, TASK-860, TASK-873, TASK-1053, TASK-1054]
findings: []
pr: null
github-issue: null
jira-key: null
---

# A filter comparing a char column with a char: refused on SQL, wrong rows on Elasticsearch, RavenDB and Cosmos DB

## Context

Found by [[TASK-150]] on 2026-11-28, which mapped `char?`. C# compiles `x.Initial == 'h'` (a `char` or `char?` column)
as a comparison of both sides widened to `int` (`Convert(x.Initial, Int32?) == 104`). The SQL parser refuses a
conversion of a `char` to a number over the row (TASK-860: "a char or bool is no number in a column"), so the filter
throws `NotSupportedException` before anything runs. Loud, so no wrong answer, but a `char` column cannot be filtered
by its value at all, on any provider; `== null` works.

The column stores the character as one-character text, so the comparison can be translated exactly by undoing the
compiler's widening when the other side is a constant that is a `char` value (compare the column with the character as
text). Ordering comparisons (`<`, `>`) would compare text by the collation, unlike C#'s code-unit order, so they likely
stay refused.

**Widened 2026-12-03 (the user's decision; P3 → P2).** Asked whether it is only SQL, measured on all eleven backends
(a `char` and a `char?` column; `==`, `!=`, a captured char, `<`, `>`, `== null`, a list `Contains`):

| Backends | `==` / `!=` / `<` / `>` of a char | `== null`, `Contains` |
|---|---|---|
| InMemory, JSON, XML, MongoDB | match C# | match |
| SQLite, PostgreSQL, MySQL, SQL Server | refused (`NotSupportedException`) | match |
| **Elasticsearch, RavenDB, Cosmos DB** | **wrong rows, no error** (`== 'h'` finds nothing, `!= 'h'` finds every row) | match |

The three document stores compare the stored character with the widened number (104), which never matches. A filtered
update or delete would act on the wrong rows. So the task is one rule for every backend: a char comparison is
translated as the character, never as its number.

A second probe (case-sensitive data, a list of `'h'`, two char columns; Elasticsearch read after its refresh):

| | `== 'h'` / `!= 'h'` | `<` / `>` | `['h'].Contains` | two char columns |
|---|---|---|---|---|
| InMemory, JSON, XML, MongoDB | match | match | match | match |
| SQLite, PostgreSQL | refused | refused | match | refused |
| SQL Server, MySQL | refused | refused | **also 'H'** | refused |
| Elasticsearch | **wrong** | **wrong** | match | refused |
| RavenDB | **wrong** | **wrong** | **also 'H'** | refused |
| Cosmos DB | **wrong** | **wrong** | match | match |

No model in the framework or any consumer has a `char` property (searched 2026-12-03), so no consumer has hit this.

**Decisions (the user, 2026-12-03):**
- A char comparison (`==`, `!=`, `Contains`) matches the **exact character**, as C# does, on every backend: `'h'` never
  matches `'H'`, even where a string `==` follows a case-insensitive collation. A `char` has no `StringComparison`
  overload, so plain `==` is the only form a caller has.
- An **ordering** comparison of a char (`<`, `<=`, `>`, `>=`) is **refused by name** on the seven backends that store it as
  text; MongoDB, InMemory, JSON and XML keep answering it. An exact translation is later work, if a consumer needs it.

## Acceptance criteria

- [x] `x.C == 'h'`, `!=`, a captured char, `char?`, and a list `Contains` of chars match what C# matches on all eleven
      backends: one cross-backend test, red first on Elasticsearch, RavenDB and Cosmos DB (wrong rows) and on the SQL four
      (refused).
- [x] An ordering comparison of a char column is translated exactly or refused by name on each backend, decided and
      tested; never a wrong answer.

## Human test plan

N/A — fully covered by automated tests.

## Outcome (2026-12-03)

- **One producer, `CharComparison` (Birko.Data.Core).** `NarrowEquality` turns `Convert(x.Letter, Int32) == 104` back
  into `x.Letter == 'h'` (a `char` met by a `char?` is widened twice, and both levels are undone); a code no char has
  (below 0, above U+FFFF) becomes the constant C# gives. `ExpressionNormalizer` calls it for every equality (SQL,
  Elasticsearch, RavenDB); Cosmos DB, which does not run the normalizer, calls `CharComparison.Narrow` first in
  `CosmosFilterRewrite.Prepare`. An ordering is left widened, and `IsOrdering` / `RefuseOrdering` /
  `RequireNoOrdering` refuse it by name on Elasticsearch, RavenDB and Cosmos DB. SQL already refused it (TASK-860).
- **Exact character, per backend:**
  - SQL: `MarkOrdinalText` treats a `char` as it treats a `string`, so TASK-873's exact equality renders a char equality
    and a list of chars' `IN` (SQL Server and MySQL had matched the other case).
  - RavenDB: `RavenFilterRewriter.Apply` is now the one place a RavenDB query takes a filter (15 call sites in the two
    stores and the index manager); a filter that reads a char runs with `exact: true`. String equality ignoring case
    elsewhere is [[TASK-1054]] (the user's decision).
  - Elasticsearch (keyword term) and Cosmos DB were already exact once the comparison was of the character.
- **Two columns:** `x.Opt == x.Letter` is answered on SQL, Cosmos DB, MongoDB and the file stores. Elasticsearch and
  RavenDB refuse any field-to-field comparison (SH-M126; RQL compares a field with a value), and still refuse this one.
- **Tests:**
  - `CharFilterContract` (`tests/Shared/StoreContract`), 25 cases, linked into all eleven backends' test projects:
    18 equality shapes, a filtered update, 6 orderings. Red first on eight backends (SQL 12-15 failing each,
    Elasticsearch 18, RavenDB 19, Cosmos DB 16); green on all eleven after, live.
  - `Task1025CharComparisonTests` (Birko.Data.Core.Tests), 17 offline: each narrowed filter compiled and run against
    the original, out-of-range codes, Cosmos DB's `Narrow`, orderings refused, an int ordering left alone.
  - `TimeSpanCharContract` gains two char equalities; `CallCastFilterContract` pinned `Letter == 'a'` as refused and
    now pins `Letter < 'b'`.
- **Regression:** the 124 test projects importing Birko.Data.Core, SQL, ElasticSearch, RavenDB or CosmosDB, live. The
  four SQL suites failed only on that pinned case (now 183 / 183 on the char contracts each). One other failure,
  `TwoUsersWithOneEmail_OnTwoInstances_OneGetsTheGrant` (Birko.Security.Grants.Stores, PostgreSQL / MySQL), fails the
  same way on unchanged `main` (3 of 3 runs, a clean worktree), so it is not this change; it passed in CI yesterday.
- **Found on the way:** MongoDB matches a null row in a two-column ordering ([[TASK-1053]]); RavenDB string equality
  ignores case ([[TASK-1054]]).

- Signed off by the user on 2026-12-03 (no visible surface; covered by the 11-backend contract).
