---
id: TASK-1159
parent: null
feature: null
# status — one of: todo, in-progress, verify (code done, sign-off pending), done, cancelled
status: todo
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

- [ ] Measure `Contains` / `StartsWith` / `EndsWith` / `Equals` with `Ordinal` and `OrdinalIgnoreCase` on both stores (rule 54).
- [ ] Each answers as C# (`OrdinalIgnoreCase`'s own case classes, as TASK-869 does for SQL) or is refused by name; the
      inverted gap declarations are removed; tests red before.

## Human test plan

N/A — fully covered by automated tests.
