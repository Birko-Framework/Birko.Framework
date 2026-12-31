---
id: TASK-1168
parent: STORY-054
# status: in-progress | in-progress | verify | done | cancelled
status: done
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

## Decision (2026-12-31, the user's)

**Protected + a new `OrderBy<T>` API.** The three `CreateSelectCommand` overloads that take raw names (two on
`AbstractConnectorBase`, one on the view connector) become `protected virtual`. Every caller is inside the connector
classes, nothing overrides them, and no consumer under C:\Source calls them. A new public overload takes `OrderBy<T>` and
resolves each sort property against `T`'s table metadata (rule 15), so no public member renders caller text (rule 34: fixed
by the API's shape). Rejected: keeping them public with a key validator. The same parameter carries the internal callers'
rendered terms, and fields and table names would stay raw.

## Acceptance criteria

- [x] No public member renders a caller-supplied ORDER BY or GROUP BY key without resolving it against the table metadata
      (rule 15) or refusing it
- [x] The internal callers keep passing their rendered terms
- [x] A regression test with the injection above: refused (or resolved), red with the old overload
- [x] Consumers told if a public signature changes

## Outcome (2026-12-31)

Built as decided: protected, plus a new `OrderBy<T>` API.

**Now protected.** These took table names, select fields and ORDER BY / GROUP BY keys as SQL text:
- the two `AbstractConnectorBase.CreateSelectCommand` overloads over names;
- the view connector's `CreateSelectCommand(command, Tables.View, …)`;
- the name-based `Select` and `SelectAsync` read funnels.

All are `protected` now. The funnels were not named in the task, but they pass caller keys straight to the builder, so
leaving them public would have kept the hole open. Every caller is inside the connector classes, nothing overrides
them, and no consumer under C:\Source calls them. The internal callers keep passing their rendered terms (ordinal and
collation order terms).

**New public overload.** `CreateSelectCommand<T>(command, conditions, OrderBy<T>?, limit, offset)`:
- resolves `T`'s table and its select fields;
- checks the conditions' columns (TASK-891);
- resolves each sort property through `ExactOrderFields`, refusing an unmapped one (rule 15).

No public member renders caller text any more (rule 34).

**Proof.** `Task1168SelectCommandShapeTests` (SQLite, 3):
- the TASK-189 injection is refused through the new overload;
- a property sort renders resolved;
- reflection finds no public `CreateSelectCommand`, `Select` or `SelectAsync` over table names.

Each fails with its fix broken: the raw funnel made public again fails the shape test, and the new overload without key
resolution fails the injection test.

Four test files called the old members on purpose: the TASK-891 name guard, the table-alias test, the TASK-832 IN-list
timing, and the PostgreSQL view reads. They now go through test subclasses that expose the protected members, so the
guards those members still owe their internal callers stay tested.

Regression: all 36 SQL-importing suites green. Respecced `bulk-filter-operations`: the visibility rule and the injection
scenario.

**Human test plan:** N/A — headless framework behaviour, fully covered by automated tests.

## Human test plan

N/A — headless framework behaviour, fully covered by automated tests.
