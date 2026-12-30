---
id: TASK-1168
parent: STORY-054
# status: todo | in-progress | verify | done | cancelled
status: todo
priority: P2
assignee: ai
created: 2026-12-30
depends-on: []
blocks: []
related: [TASK-189]
findings: [SH-L138]
pr: null
github-issue: null
jira-key: null
---

# The public CreateSelectCommand overloads write ORDER BY and GROUP BY keys into the SQL as given

## Context

Spawned from [[TASK-189]], which confirmed SH-L138 by running it. On SQLite:
```
connector.CreateSelectCommand(cmd, new[] { "P189Rows" }, fields, null,
    new Dictionary<string, bool> { ["Name; DROP TABLE P189Rows --"] = true })
```
returned `SELECT Name FROM "P189Rows" AS P189Rows ORDER BY Name; DROP TABLE P189Rows -- DESC`.

The store paths resolve every key first: `ExactOrderFields` (TASK-1150) and the aggregate key resolution (TASK-706). But
the `AbstractConnectorBase.CreateSelectCommand` overloads that take `IDictionary<string, bool> orderFields` (and
`groupFields`) are public, and they interpolate the keys with no resolution (`AbstractConnectorBase.cs:2427/2431`).

Not fixed in TASK-189: the same parameter also carries already-rendered terms from those internal callers (ordinal order
terms, string collation terms). A validator on the key would break them, and rule 34 says a parameter that carries SQL is
contained by the API's **shape**, not by a validator. Deciding the shape is a public-API change, for example:
- an internal overload for rendered terms beside a public one that resolves property names;
- the public overload taking `OrderBy<T>` only.

## Acceptance criteria

- [ ] No public member renders a caller-supplied ORDER BY or GROUP BY key without resolving it against the table metadata
      (rule 15) or refusing it
- [ ] The internal callers keep passing their rendered terms
- [ ] A regression test with the injection above: refused (or resolved), red with the old overload
- [ ] Consumers told if a public signature changes

## Human test plan

N/A — headless framework behaviour, fully covered by automated tests.
