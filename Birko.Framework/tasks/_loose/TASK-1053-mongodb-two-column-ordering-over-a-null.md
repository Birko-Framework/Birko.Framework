---
id: TASK-1053
parent: null
feature: null
# status: todo | in-progress | verify | done | cancelled
status: todo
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

# MongoDB: an ordering of two columns matches a row where one of them is null

## Context

Found by [[TASK-1025]]'s char filter contract on 2026-12-03. On MongoDB, `x => x.Letter > x.Opt` (a `char` and a
`char?`) returned the row whose `Opt` is null. C# answers false for any lifted comparison with null, so it matches only
non-null rows. MongoDB ranks null below every value, so `value > null` is true there.

TASK-867 fixed this for a comparison with a null **constant** (`x.Score > null`, `NullOrderingFold`); a comparison of two
**columns**, either of which may hold null, is not covered. Measured only for the char pair; the same shape over two
`int?` columns (or any nullable pair) is expected to behave the same, but is not measured yet. Measure that first.

A wrong answer with no error. A filtered update or delete with such a filter would touch the null rows too.

## Acceptance criteria

- [ ] Measured over at least two nullable types (char and int), red first.
- [ ] `<`, `<=`, `>`, `>=` of two columns match no row where either is null, as C#; a store contract covers it.
- [ ] Checked on the other backends with native ordering (Cosmos DB, Elasticsearch scripts) in the same test.

## Human test plan

N/A — fully covered by automated tests.
