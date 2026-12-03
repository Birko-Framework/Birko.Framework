---
id: TASK-1054
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: todo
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

- [ ] Measured: `==`, `!=`, a list's `Contains`, on strings that differ by case, accent and trailing space; red first.
- [ ] The user decides: exact as C# (as SQL since TASK-873), or RavenDB's matching kept and documented.
- [ ] If exact: through `RavenFilterRewriter.Apply`; `StringEqualityContract` (or a sibling) runs on RavenDB.
- [ ] Symbio told, if what its RavenDB queries return changes.

## Human test plan

N/A — fully covered by automated tests.
