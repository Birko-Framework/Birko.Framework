---
id: TASK-1054
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: done
priority: P2
assignee: agent
created: 2026-12-03
depends-on: []
blocks: []
related: [TASK-1025, TASK-873]
findings: []
pr: null
github-issue: null
jira-key: null
---

# RavenDB: a string equality ignores case, unlike C# and every SQL provider

## Context

Found by [[TASK-1025]] on 2026-12-03. RavenDB compares text ignoring case unless a query asks for exact matching, and
Birko's RavenDB stores never ask. So `x.Code == "abc"` also matches `"ABC"`, and a list's `Contains` matches the other
case too (measured for chars; the string case is the same mechanism and is to be measured here). Nothing records it:
`StringEqualityContract` runs only on the SQL providers, which made string equality exact in [[TASK-873]] (the user's
decision, 2026-11-09).

TASK-1025 made a RavenDB filter that reads a char run exact (`RavenFilterRewriter.Apply`, the one place a RavenDB query
takes a filter); any string comparison in that same filter is then exact too. Every other filter still ignores case.
By the user's decision (2026-12-03) the string question is decided here, on its own, because it changes what a
RavenDB-backed consumer's queries return: Symbio can run on RavenDB (`Symbio.DataAccess/DataProviderConfig.cs`).

## Acceptance criteria

- [x] Measured: `==`, `!=`, a list's `Contains`, on strings that differ by case, accent and trailing space; red first.
- [x] The user decides: exact as C# (as SQL since TASK-873), or RavenDB's matching kept and documented.
- [x] If exact: through `RavenFilterRewriter.Apply`; `StringEqualityContract` (or a sibling) runs on RavenDB.
- [x] Symbio told (what its RavenDB string queries return changes).

## Human test plan

N/A — fully covered by automated tests.

## Outcome (2026-12-03)

- **Measured on all eleven backends** (strings differing by case, accent and a trailing space; `==`, `!=`, a captured
  value, a list's `Contains`, `string.Equals(…, Ordinal)`, two columns): **only RavenDB was wrong**: `== "abc"` also
  matched `ABC`, `!= "abc"` missed it, `{"abc"}.Contains` matched it. Accents and the trailing space were already exact
  there. Every other backend was exact. (Elasticsearch and Cosmos DB refuse `string.Equals(…, Ordinal)` by name, and
  Elasticsearch and RavenDB any two-field comparison: refusals, not wrong answers.)
- **The user's decision (2026-12-03): exact, as C#.** Symbio's production runs PostgreSQL, exact since TASK-873, so this
  brings RavenDB in line with it and with the other ten backends.
- **Fix:** `RavenFilterRewriter.Apply`, the one place a RavenDB query takes a filter (TASK-1025), now always runs it with
  `exact: true` (before: only a filter that read a char). A case-insensitive match is no longer expressible on RavenDB,
  as on SQL; `ToLower()` was already a recorded RavenDB refusal.
- **Tests:** `StringExactContract` (`tests/Shared/StoreContract`), 11 cases on all eleven backends, red first on RavenDB
  with the fix stashed (8 failing), green on all eleven after (live).

- Signed off by the user on 2026-12-03.
